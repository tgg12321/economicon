// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Reports;
using Microsoft.Extensions.Logging;

namespace Economicon.Moments;

/// <summary>
/// A moment report on the key its pack binds it to: what a game's program hands its host as the interface
/// step, which on one press of that key selects the picture, asks the simulation for a copy of its world,
/// begins collecting one report and opens the note box over whatever the game is drawing. The note is
/// submitted or the request given up from that box, or from <see cref="Submit"/> and <see cref="Cancel"/>.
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
/// <para>
/// <b>Whose keyboard it is.</b> While a note is being typed, every key and the pointer over the box are the
/// box's: the host is told so and leaves the game's own bindings unresolved for them, which is why the
/// letters of a note never also walk a player across his map. The frame the note is submitted or given up in
/// is still the box's - it is the frame of its own click - and every frame after it is the game's again.
/// </para>
/// </remarks>
public sealed partial class MomentReporting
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

    /// <summary>What the box says between the note being submitted and the bundle being closed.</summary>
    private const string TheReportIsBeingWritten = "Writing your report.";

    /// <summary>What it says between the moment being given up and the last of it being let go.</summary>
    private const string TheMomentIsBeingGivenUp = "Giving this moment up.";

    /// <summary>What it says of a report that was given up, which published nothing.</summary>
    private const string NothingWasKept = "This moment was given up. No report was kept.";

    private readonly GameHost _host;
    private readonly MomentRequests _requests;
    private readonly NoteBox _box;
    private readonly RunFacts _run;
    private readonly MachineFacts _machine;
    private readonly CopyTheState _copyTheWorld;
    private readonly JsonLinesLogger _log;
    private readonly KeySet _keysTaken = new();

    // The box's own clipboard. A player cutting and pasting inside his note is cutting and pasting inside the
    // box, and reaching the system's would make a game's program hand one in for a window a report may not
    // even have (Economicon.DevTools.DevelopmentTools keeps its own for the same reason).
    private readonly InMemoryClipboard _clipboard = new();

    // The clock the box's pointer frames are timed by, which is what a hover and a double click are measured
    // against. Monotonic and the report's own, so nothing of a game's or a world's time reaches a screen.
    private readonly Stopwatch _since = Stopwatch.StartNew();

    // Read once, because reading an id from its text splits the text in two and a frame may allocate nothing.
    private readonly NamespacedId _reportAction = ReportAction;

    // Read once, because reading an id from its text splits the text in two and a frame may allocate nothing.

    private long _pressedAt;

    // Whether everything a press would otherwise make has been made. Latched, so a prepared report pays one
    // predicate a frame and takes no lock: a slot a capture holds already has the buffer that capture needed,
    // so "nothing left to make" is never a busy slot hiding work (GameHost.PrepareOnePieceOfACapture).
    private bool _thePressIsPreparedFor;

    // The request the one copy in flight was asked for, or null while none is, read and written on the
    // thread that draws as every other field here is. The request and not a flag, because a copy is only
    // ever the state of the moment it was taken for (see TakeTheCopyOfTheWorldIfItCameBack).
    private MomentBeingCollected? _theCopyWasAskedForBy;

    /// <summary>
    /// Reports of moments in <paramref name="host"/>, collected as <paramref name="requests"/> allows and
    /// noted in <paramref name="box"/>, for a run of <paramref name="run"/> on <paramref name="machine"/>,
    /// whose world <paramref name="copyTheWorld"/> copies and whose diagnostics go to
    /// <paramref name="log"/>.
    /// </summary>
    /// <param name="host">The host the key is read in and the picture taken from.</param>
    /// <param name="requests">The reports the run has outstanding, which the game owns and disposes.</param>
    /// <param name="box">The box the note is typed in, which the game draws and this opens.</param>
    /// <param name="run">What the run has loaded, as the run itself publishes it.</param>
    /// <param name="machine">The machine the run is on, read once by the game rather than once a press.</param>
    /// <param name="copyTheWorld">
    /// The game's own copy of its world, run on the simulation's thread between two ticks.
    /// </param>
    /// <param name="log">Where each request's outcome is written, without the note the player typed.</param>
    public MomentReporting(
        GameHost host,
        MomentRequests requests,
        NoteBox box,
        RunFacts run,
        MachineFacts machine,
        CopyTheState copyTheWorld,
        JsonLinesLogger log)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(copyTheWorld);
        ArgumentNullException.ThrowIfNull(log);

        _host = host;
        _requests = requests;
        _box = box;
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
    /// How many pieces of the work a report needs only once have had to be made: the thread a picture is
    /// written on and the buffer its pixels come back through. A frame that raises this did one-time work,
    /// and a press frame that raises it did that work where the player is watching, which is the hitch
    /// <see cref="WhatTheReportTook"/> prepares against over the frames before a press
    /// (.claude/rules/performance.md, .claude/rules/visibility.md).
    /// </summary>
    public int OneTimePiecesMade => _host.PiecesOfACaptureMade;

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
        PrepareOnePieceOfWhatAPressNeeds();

        // Read before anything of this frame is acted on: the frame a note is submitted or given up in is
        // the frame of the box's own click, so the box keeps that frame's keys and pointer and the game has
        // every frame after it (goal.md, "One ordinary bound action starts a report in a hosted game").
        var thisFrameIsTheBoxs = _box.TheNoteIsBeingTyped;
        LayOutTheBoxIfItIsUp();
        WhatTheKeyboardDid(input);
        if (_box.TheNoteIsBeingTyped)
        {
            _ = _box.ReportPointerAndGiveWhatIsBound(WhatThePointerDid(input));
            WhateverThePlayerAsked();
        }

        TakeTheCopyOfTheWorldIfItCameBack();
        TakeWhateverEnded();
        _box.CloseWhenItsLastWordHasStood();
        if (!thisFrameIsTheBoxs && !_box.TheNoteIsBeingTyped)
        {
            return new TakenInput { KeysTaken = _keysTaken };
        }

        // Every key, because the box holds a field a letter belongs to: the one the report is bound to was
        // added as it was read, and the rest would otherwise reach whatever the game bound them to.
        _keysTaken.AddEveryKey();
        return new TakenInput
        {
            KeysTaken = _keysTaken,
            PointerIsTaken = _box.Tree.PointerIsTaken,
            TextIsBeingTyped = _box.Tree.KeyboardIsTaken,
        };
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
            switch (happened.Kind)
            {
                case InputEventKind.KeyPress or InputEventKind.KeyRepeat:
                    WhatAKeyDid(input, happened);
                    break;

                // What the system says was typed, which is the only place a note's characters come from: the
                // physical keys the bindings name say nothing about the letter a layout puts on them
                // (goal.md, "One ordinary bound action starts a report in a hosted game").
                case InputEventKind.TypedText when _box.Tree.KeyboardIsTaken:
                    _box.Type(happened.Text);
                    break;
                case InputEventKind.Composition when _box.Tree.KeyboardIsTaken:
                    _box.Compose(happened.Text, happened.CompositionCaret);
                    break;
                default:
                    break;
            }
        }
    }


    /// <summary>
    /// Asks for a report of this frame without a key being pressed: the picture is selected, the simulation
    /// asked for a copy of its world and the box opened for the note, exactly as the bound key does it. This
    /// is the way a game's own code and a presentation mod's reach a report (goal.md, "Moddability"), and it
    /// is refused for the same reasons a press is (<see cref="Refused"/>).
    /// </summary>
    /// <remarks>
    /// Called from the thread that draws, as every other call here is: it reads the frame the window last
    /// showed and queues the copy of the world, both of which are the host's and the frame's.
    /// </remarks>
    public void AskForAReport()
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

        WhatThePressItselfDoes(request);
        TheReport = new HowTheReportIsGoing(
            request.Report.Id, request.Report.Folder, Ended: null, Stage: null, TimeSpan.Zero, Why: null);
        _log.Write(
            LogLevel.Information,
            "a moment report is being collected: {Report} in {Folder}",
            request.Report.Id,
            request.Report.Folder);
    }

    // The work one press does, which is the only frame of a report that does any at all: each part of it
    // opens a zone of its own, so a frame that was slow says which part of the press it spent the time on
    // rather than reporting the press whole (ReportZones).
    //
    // The picture is selected before the box is opened, so what the window last showed is what the file gets
    // and the box the player is about to type in is in no frame of it (goal.md, "Capture the selected current
    // window picture before the note interface obscures it").
    private void WhatThePressItselfDoes(MomentBeingCollected request)
    {
        using (OpenThePictureZone())
        {
            request.PictureSelected(TheFrameTheWindowLastShowed(request));
        }

        using (OpenTheBoxZone())
        {
            _box.AskForANote();
        }

        LayOutTheBoxIfItIsUp();
        using (OpenTheCopyZone())
        {
            AskTheSimulationForACopy(request);
        }
    }

    // One piece of the work a press would otherwise do in its own frame, taken here instead: a frame of the
    // idle report path makes at most one of them, so none of those frames costs what a press used to and the
    // press that follows them makes nothing (work/moment-report-frame/goal.md, "Done when"; progress.md, T3).
    //
    // Before the frame's keys are read, so a press landing in the same frame finds its work already done
    // rather than sharing the frame with the piece this made.
    private void PrepareOnePieceOfWhatAPressNeeds()
    {
        if (_thePressIsPreparedFor)
        {
            return;
        }

        _thePressIsPreparedFor = !_host.PrepareOnePieceOfACapture();
    }

    // A press that got no report, with the reason. The box says it, so a player who pressed the key and saw
    // nothing happen learns why - unless a note is already being typed, where the box standing in front of
    // him is the answer and saying anything in it would take the note he has written so far.
    private void Refuse(string why)
    {
        Refused = why;
        if (!_box.TheNoteIsBeingTyped)
        {
            _box.ItsLastWord(why);
            LayOutTheBoxIfItIsUp();
        }

        _log.Write(LogLevel.Information, "a moment report was refused: {Why}", why);
    }

}
