// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using Economicon.Render;
using Economicon.Reports;
using Microsoft.Extensions.Logging;

namespace Economicon.Moments;

/// <summary>
/// The evidence of a moment, gathered around the press that asked for it: the picture of the frame the
/// window last showed and the views that drew it, the copy of the world the simulation takes at a boundary
/// of its own, and what the run says became of each request once its bundle is closed or given up.
/// </summary>
public sealed partial class MomentReporting
{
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

        // The capture begins here and is a part of the press of its own: the first one of a run makes the
        // thread that writes the files and the buffer a whole window of pixels is downloaded into
        // (GameHost.TryCaptureFrame, CaptureSlot.Download). A press that came before the preparation took
        // its own first picture here, so there is none left to take ahead of it (TakeOnePictureAhead).
        _onePictureWasTakenAhead = true;
        using var capture = OpenTheCaptureZone();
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
        if (_theCopyWasAskedForBy is not null)
        {
            // Nothing is coming for this request, so its state stage is finished here and it is published
            // with the picture, the log and the note, saying why there is no save.
            request.StateCopied(new StateOfTheMoment(_host.Tick, Write: null, TheLastCopyHadNotComeBack));
            return;
        }

        _host.QueueStateCopy(_copyTheWorld);
        _theCopyWasAskedForBy = request;
    }

    private void TakeTheCopyOfTheWorldIfItCameBack()
    {
        if (_theCopyWasAskedForBy is not { } asked || !_host.TryReadStateCopy(out var copied))
        {
            return;
        }

        _theCopyWasAskedForBy = null;

        // The copy belongs to the request it was asked for and to no other: a request given up while its
        // copy was still being taken drops it where it arrives, and the report pressed meanwhile was told on
        // its own press that no copy was coming. Handing it to whoever is collecting now would make a world
        // copied for an earlier moment the state behind this one's picture, which is older than it
        // (adversary round 1, F2).
        asked.StateCopied(copied);
    }

    // What the box says of a report that has ended: where the bundle is, which is the one thing the player
    // has to be told, or what failed and why. A failure still leaves him the folder in the log and the rest
    // of the moment in it (questions.md, A4), so what is said here is the stage rather than a path he would
    // find half a report at.
    private static string WhatBecameOfIt(MomentThatEnded ended) => ended.How switch
    {
        HowAMomentEnded.Published => string.Create(
            CultureInfo.InvariantCulture, $"Your report is in {ended.Folder}"),
        HowAMomentEnded.Cancelled => NothingWasKept,
        _ => string.Create(
            CultureInfo.InvariantCulture,
            $"The report failed while {ended.Stage ?? "it was being collected"}: {ended.Why ?? "no reason was given"}"),
    };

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
            _box.ItsLastWord(WhatBecameOfIt(ended));
            LayOutTheBoxIfItIsUp();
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
