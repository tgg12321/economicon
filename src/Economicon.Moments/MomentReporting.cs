// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Reports;
using Microsoft.Extensions.Logging;

namespace Economicon.Moments;

/// <summary>
/// A moment report on the key its pack binds it to: what a game's program hands its host as the interface
/// step, which on one press of that key selects the picture, asks the simulation for a copy of its world and
/// begins collecting one report. The player's note is submitted or the request cancelled from whatever is
/// showing him the box (<see cref="Submit"/> and <see cref="Cancel"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>What a game hands in.</b> Its own run and machine facts, its own copy of its world and its own logger:
/// nothing here knows a game, a sample or a mod by name, and nothing here reads a store. The reports a run
/// may have outstanding, how much of its log they hold and how long they wait for evidence are
/// <see cref="MomentRequests"/>' and the game's, not this surface's
/// (<see cref="MomentReportLimits"/>).
/// </para>
/// <para>
/// <b>What a frame costs.</b> Nothing on the heap while no key is pressed: the action's id is read once
/// here, the keys taken go into one set that is cleared and filled again, and the two answers a frame reads -
/// the copy of the world coming back and a request having ended - are read without waiting on either. The
/// press itself selects the picture and queues the copy, which is the only frame of the whole report that
/// does any work at all (.claude/rules/performance.md).
/// </para>
/// <para>
/// <b>One at a time.</b> A press while a request is still collecting is refused with the reason, never
/// queued: a second report of the same moment is the same report, and the note the player is typing belongs
/// to the request that is already open (<see cref="Refused"/>).
/// </para>
/// </remarks>
public sealed class MomentReporting
{
    /// <summary>What a press is told while the report before it is still being collected.</summary>
    private const string OneReportAtATime =
        "a report of this moment is already being collected; submit or cancel it first";

    /// <summary>What a press is told once the game has been asked to close.</summary>
    private const string TheGameIsClosing = "the game is closing, so no report can be collected now";

    /// <summary>What a report that was asked for before anything had been drawn says of its picture.</summary>
    private const string NothingHadBeenDrawn = "no frame had been drawn to take a picture of";

    /// <summary>What a report says of its picture when every capture slot the host keeps is busy.</summary>
    private const string NoCaptureWasFree = "no capture was free to take the picture";

    /// <summary>What a report says of its state when the copy the one before it asked for is still coming.</summary>
    private const string TheLastCopyHadNotComeBack =
        "the copy of the world the report before this one asked for had not come back yet";

    private readonly GameHost _host;
    private readonly MomentRequests _requests;
    private readonly RunFacts _run;
    private readonly MachineFacts _machine;
    private readonly CopyTheState _copyTheWorld;
    private readonly JsonLinesLogger _log;
    private readonly KeySet _keysTaken = new();

    // Read once, because reading an id from its text splits the text in two and a frame may allocate nothing.
    private readonly NamespacedId _reportAction = ReportAction;

    // Read once, because reading an id from its text splits the text in two and a frame may allocate nothing.

    private long _pressedAt;
    private bool _theWorldIsBeingCopied;

    /// <summary>
    /// Reports of moments in <paramref name="host"/>, collected as <paramref name="requests"/> allows, for a
    /// run of <paramref name="run"/> on <paramref name="machine"/>, whose world
    /// <paramref name="copyTheWorld"/> copies and whose diagnostics go to <paramref name="log"/>.
    /// </summary>
    /// <param name="host">The host the key is read in and the picture taken from.</param>
    /// <param name="requests">The reports the run has outstanding, which the game owns and disposes.</param>
    /// <param name="run">What the run has loaded, as the run itself publishes it.</param>
    /// <param name="machine">The machine the run is on, read once by the game rather than once a press.</param>
    /// <param name="copyTheWorld">
    /// The game's own copy of its world, run on the simulation's thread between two ticks.
    /// </param>
    /// <param name="log">Where each request's outcome is written, without the note the player typed.</param>
    public MomentReporting(
        GameHost host,
        MomentRequests requests,
        RunFacts run,
        MachineFacts machine,
        CopyTheState copyTheWorld,
        JsonLinesLogger log)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(copyTheWorld);
        ArgumentNullException.ThrowIfNull(log);

        _host = host;
        _requests = requests;
        _run = run;
        _machine = machine;
        _copyTheWorld = copyTheWorld;
        _log = log;

        // The slots the host keeps for pictures are the memory a run's captures hold, and the run's report
        // limits are where that number is set (MomentReportLimits.PicturesHeldAtOnce).
        host.PicturesHeldAtOnce = requests.PicturesHeldAtOnce;
    }

    /// <summary>
    /// The action one report is collected on, which the engine's own report pack binds to a key. A player's
    /// or a mod's pack moves it by patching that binding, so nothing here and nothing else in the engine
    /// names a key.
    /// </summary>
    public static NamespacedId ReportAction => new("economicon.moments:report-a-moment");

    /// <summary>
    /// The pack the report's key comes out of, which travels beside this assembly. A game adds it to its
    /// load order beside its own content, down the same path a mod's pack goes.
    /// </summary>
    public static string PackFolder =>
        Path.Combine(AppContext.BaseDirectory, "packs", "economicon.moments");

    /// <summary>
    /// The request a press began and the note has not been submitted or cancelled for, or null when no
    /// report is being collected. Whatever shows the player his note box opens while this is not null.
    /// </summary>
    public MomentBeingCollected? Collecting { get; private set; }

    /// <summary>
    /// Why the last press got no report, or null when the last press got one. Shown to the player as the
    /// refusal it is: nothing was queued and the report already collecting was left alone.
    /// </summary>
    public string? Refused { get; private set; }

    /// <summary>
    /// What the run reports of the newest request: pending while it collects, then how it ended, with the
    /// stage, the time and the folder. Null until the first press.
    /// </summary>
    public HowTheReportIsGoing? TheReport { get; private set; }

    /// <summary>
    /// What a report takes of one frame's input, which is what a host asks its interface for after the pump
    /// and before it resolves its bindings. The report's own key is taken, so the game never acts on the
    /// press that began a report; every other key reaches the game as before.
    /// </summary>
    /// <param name="input">The frame's input, whose key events are read in the order they happened.</param>
    public TakenInput WhatTheReportTook(InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);
        _keysTaken.Clear();
        WhatTheKeyboardDid(input);
        TakeTheCopyOfTheWorldIfItCameBack();
        TakeWhateverEnded();
        return new TakenInput { KeysTaken = _keysTaken };
    }

    /// <summary>
    /// Finishes the report being collected with the note the player typed. A press whose request has already
    /// ended, and a call with no report open, do nothing.
    /// </summary>
    public void Submit(string note)
    {
        ArgumentNullException.ThrowIfNull(note);
        if (Collecting is { } request)
        {
            _requests.Submit(request, note);
        }
    }

    /// <summary>
    /// Gives the report being collected up: nothing is published, the copy of the world it held goes and its
    /// folder with it. A call with no report open does nothing.
    /// </summary>
    public void Cancel()
    {
        if (Collecting is { } request)
        {
            _requests.Cancel(request);
        }
    }

    // One key of the frame: the press the report is bound to and nothing else. A repeat is not a press, so a
    // hand resting on the key collects one moment rather than one a frame. Which key this is stays the pack's
    // business: the bindings are asked what the key means, with the modifiers the frame held.
    private void WhatTheKeyboardDid(InputState input)
    {
        for (var at = 0; at < input.EventCount; at++)
        {
            var happened = input.EventAt(at);
            if (happened.Kind != InputEventKind.KeyPress
                || !_host.Bindings.TryAction(happened.Key, input, out var action)
                || action != _reportAction)
            {
                continue;
            }

            // Taken whether or not a report is begun: the key belongs to the report either way, so a refused
            // press does not also act on the game.
            _keysTaken.Add(happened.Key);
            BeginAReport();
        }
    }

    private void BeginAReport()
    {
        // A host that has been asked to close has told its simulation to stop, and asking a stopping
        // simulation for a copy of its world throws: a press in that frame is refused instead, as a press
        // beyond the run's bound is (GameHost.RequestStop, MomentRequests.TryBegin).
        if (_host.StopRequested)
        {
            Refuse(TheGameIsClosing);
            return;
        }

        if (Collecting is not null)
        {
            Refuse(OneReportAtATime);
            return;
        }

        if (!_requests.TryBegin(_run, _machine, out var request, out var refused))
        {
            Refuse(refused);
            return;
        }

        _pressedAt = Stopwatch.GetTimestamp();
        Collecting = request;
        Refused = null;
        request.PictureSelected(TheFrameTheWindowLastShowed(request));
        AskTheSimulationForACopy(request);
        TheReport = new HowTheReportIsGoing(
            request.Report.Id, request.Report.Folder, Ended: null, Stage: null, TimeSpan.Zero, Why: null);
        _log.Write(
            LogLevel.Information,
            "a moment report is being collected: {Report} in {Folder}",
            request.Report.Id,
            request.Report.Folder);
    }

    private void Refuse(string why)
    {
        Refused = why;
        _log.Write(LogLevel.Information, "a moment report was refused: {Why}", why);
    }

    // The picture is selected here, on the press, and never after the player has typed: what the window last
    // showed is what the file gets. The capture itself reads the pixels and writes the PNG on its own thread
    // (GameHost.TryCaptureFrame), so no frame waits for it.
    private PictureOfTheMoment TheFrameTheWindowLastShowed(MomentBeingCollected request)
    {
        if (!_host.AFrameHasBeenShown)
        {
            return new PictureOfTheMoment(Frame: 0, ShownTick: null, Views: [], NothingHadBeenDrawn);
        }

        var views = TheViewsThatFrameDrew();
        return _host.TryCaptureFrame(request.Report.Picture, WhatBecameOfThePicture(request), out var frame)
            ? new PictureOfTheMoment(frame, _host.Report.PublicationTick, views, NotWritten: null)
            : new PictureOfTheMoment(Frame: frame, ShownTick: null, Views: [], NoCaptureWasFree);
    }

    // Every view the frame drew with the publication each showed, so a reader of the manifest can explain
    // why the save's tick is not the one in the picture. Taken on the press and not on a frame.
    private ImmutableArray<ViewInThePicture> TheViewsThatFrameDrew()
    {
        var drawn = _host.Report.ViewsShown;
        var views = ImmutableArray.CreateBuilder<ViewInThePicture>(drawn);
        for (var at = 0; at < drawn; at++)
        {
            views.Add(_host.Report.ViewShownAt(at));
        }

        return views.MoveToImmutable();
    }

    private static FrameCaptured WhatBecameOfThePicture(MomentBeingCollected request) =>
        captured => request.PictureWritten(captured.Failure?.Message);

    // The copy is asked for on the press and answered on the simulation's own thread between two ticks. One
    // copy is in flight at a time: a request whose own copy was still coming when it was given up leaves it
    // to be read and dropped by a later frame, and the press that lands meanwhile gets no save rather than a
    // frame that throws.
    private void AskTheSimulationForACopy(MomentBeingCollected request)
    {
        if (_theWorldIsBeingCopied)
        {
            // Nothing is coming for this request, so its state stage is finished here and it is published
            // with the picture, the log and the note, saying why there is no save.
            request.StateCopied(new StateOfTheMoment(_host.Tick, Write: null, TheLastCopyHadNotComeBack));
            return;
        }

        _host.QueueStateCopy(_copyTheWorld);
        _theWorldIsBeingCopied = true;
    }

    private void TakeTheCopyOfTheWorldIfItCameBack()
    {
        if (!_theWorldIsBeingCopied || !_host.TryReadStateCopy(out var copied))
        {
            return;
        }

        _theWorldIsBeingCopied = false;

        // A request that was given up while its copy was still being taken is gone, and the copy goes with
        // this frame rather than being held for a report nobody will read.
        Collecting?.StateCopied(copied);
    }

    // Whatever the run's requests have finished with, oldest first. The time is measured from the last press
    // this surface read, which is the request's own for as long as this surface is the only thing that begins
    // one - which it is for a run whose reports all come from the key.
    private void TakeWhateverEnded()
    {
        while (_requests.TryTakeWhatEnded(out var ended))
        {
            if (Collecting is { } mine && string.Equals(mine.Report.Id, ended.Id, StringComparison.Ordinal))
            {
                Collecting = null;
            }

            var took = Stopwatch.GetElapsedTime(_pressedAt);
            TheReport = new HowTheReportIsGoing(
                ended.Id, ended.Folder, ended.How, ended.Stage, took, ended.Why);
            _log.Write(
                LogLevel.Information,
                "a moment report ended: {Report} {Outcome} at stage {Stage} ({Why}) in {Folder} after {Milliseconds} ms",
                ended.Id,
                ended.How.ToString(),
                ended.Stage ?? "-",
                ended.Why ?? "-",
                ended.Folder,
                (long)took.TotalMilliseconds);
        }
    }
}
