// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.Reports;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// What a host does for one moment report: it asks the simulation to copy its world between two ticks, and
/// it keeps drawing while the picture is still being written and while that copy has not come back
/// (goal.md, "Capture stays off the frame's critical path").
/// </summary>
public partial class GameHostTests
{
    /// <summary>
    /// The copy runs on the simulation's own thread, between two ticks, so no frame ever reads a store a
    /// tick is changing. The tick it answers is the boundary it was taken at and not the one the frame
    /// happened to see.
    /// </summary>
    [Test]
    public void QueueStateCopy_CopiesTheWorldOnTheSimulationThreadAtABoundary()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(
            log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release);
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), new Clock());
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        host.QueueStep(3);
        Stepped(host, 3);
        var copiedOn = 0;

        host.QueueStateCopy(tick =>
        {
            copiedOn = Environment.CurrentManagedThreadId;
            return new StateOfTheMoment(tick, to => to.Write("the world"u8), NotCopied: null);
        });

        var copied = default(StateOfTheMoment);
        Assert.That(SpinWait.SpinUntil(() => host.TryReadStateCopy(out copied), 5000), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(copied.Tick, Is.EqualTo(3), "the boundary the copy was taken at");
            Assert.That(copied.Write, Is.Not.Null);
            Assert.That(
                copiedOn,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "a frame never copies the world itself");
            Assert.That(host.TryReadStateCopy(out _), Is.False, "a copy is read once");
        });
    }

    /// <summary>
    /// A request's picture is written by the capture's own thread and its state copied by the simulation's.
    /// The frame waits for neither: it goes on drawing while both are held, which is what keeps a report off
    /// the frame's critical path.
    /// </summary>
    [Test]
    public void FramesGoOnWhileAMomentsPictureIsBeingWrittenAndItsStateHasNotBeenCopied()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(
            log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        using var white = WhiteTexture(host);
        using var letThePictureFinish = new ManualResetEventSlim();
        using var pictureWritten = new ManualResetEventSlim();
        using var copyTheWorld = new ManualResetEventSlim();
        var probe = new Probe(entered, release);
        host.OpenView(Mark, frame => Fill(frame, white, Red));
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), new Clock());
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        var drawnBefore = host.NextFrame(Window).SubmittedFrame;

        var taking = host.TryCaptureFrame(
            Path.Combine(_pictures, "moment.png"),
            _ =>
            {
                letThePictureFinish.Wait(ACaptureThatHasStopped);
                pictureWritten.Set();
            },
            out var frame);
        host.QueueStateCopy(tick =>
        {
            copyTheWorld.Wait(ACaptureThatHasStopped);
            return new StateOfTheMoment(tick, to => to.Write("the world"u8), NotCopied: null);
        });
        var drawnWhileHeld = host.NextFrame(Window).SubmittedFrame;
        host.NextFrame(Window);
        var lastDrawn = host.NextFrame(Window).SubmittedFrame;
        var copyCameBack = host.TryReadStateCopy(out _);

        letThePictureFinish.Set();
        copyTheWorld.Set();
        Assert.That(SpinWait.SpinUntil(() => host.TryReadStateCopy(out _), 5000), Is.True);
        Assert.That(pictureWritten.Wait(ACaptureThatHasStopped), Is.True);
        host.WaitForEveryPicture();
        Assert.Multiple(() =>
        {
            Assert.That(taking, Is.True);
            Assert.That(frame, Is.EqualTo(drawnBefore));
            Assert.That(drawnWhileHeld, Is.GreaterThan(drawnBefore), "the frame did not wait for the picture");
            Assert.That(lastDrawn, Is.GreaterThan(drawnWhileHeld), "nor for the copy of the world");
            Assert.That(copyCameBack, Is.False, "the copy was still held while those frames were drawn");
        });
    }

    /// <summary>
    /// The whole of one request against a real host: the picture comes from the window's own capture, the
    /// copy from the simulation's own boundary, and the bundle is written on a thread of its own while the
    /// frames go on. Holding the writing holds nothing the frame does.
    /// </summary>
    [Test]
    public void AMomentsBundleIsWrittenOnItsOwnThreadWhileTheFramesGoOn()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(
            log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        using var white = WhiteTexture(host);
        using var letTheSaveFinish = new ManualResetEventSlim();
        var probe = new Probe(entered, release);
        host.OpenView(Mark, frame => Fill(frame, white, Red));
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), new Clock());
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        host.NextFrame(Window);
        var report = MomentReport.Begun(_pictures, TimeProvider.System);
        using var collecting = new MomentBeingCollected(
            report, new RunFacts { Game = "the till 1.4.0" }, new MachineFacts(), null);

        host.TryCaptureFrame(
            report.Picture, taken => collecting.PictureWritten(taken.Failure?.Message), out var frame);
        collecting.PictureSelected(
            new PictureOfTheMoment(frame, host.Report.PublicationTick, Views: [], NotWritten: null));
        host.QueueStateCopy(tick => new StateOfTheMoment(
            tick,
            to =>
            {
                letTheSaveFinish.Wait(ACaptureThatHasStopped);
                to.Write("the world behind the picture"u8);
            },
            NotCopied: null));
        Assert.That(
            SpinWait.SpinUntil(() => host.TryReadStateCopy(out var copied) && Told(collecting, copied), 5000),
            Is.True);
        var writing = Task.Run(() => collecting.CollectTheEvidence(TimeSpan.FromSeconds(30)));
        var drawnWhileWriting = host.NextFrame(Window).SubmittedFrame;
        host.NextFrame(Window);
        var lastDrawn = host.NextFrame(Window).SubmittedFrame;

        letTheSaveFinish.Set();
        Assert.That(writing.GetAwaiter().GetResult(), Is.True);
        collecting.Published("the till jammed");
        host.WaitForEveryPicture();
        var picture = new PngDecoder().Read(File.ReadAllBytes(report.Picture), report.Picture);
        Assert.Multiple(() =>
        {
            Assert.That(lastDrawn, Is.GreaterThan(drawnWhileWriting), "the frames went on while it was written");
            Assert.That(At(picture, 1, 1), Is.EqualTo(Red), "the picture is of the frame the window showed");
            Assert.That(File.ReadAllText(report.Save), Is.EqualTo("the world behind the picture"));
            Assert.That(
                File.Exists(Path.Combine(report.Folder, MomentReport.FileName)),
                Is.True,
                "and the manifest says the report is finished");
        });
    }

    // Told once, as the frame tells it: a spin that reads the copy and hands it over in the same step.
    private static bool Told(MomentBeingCollected collecting, StateOfTheMoment copied)
    {
        collecting.StateCopied(copied);
        return true;
    }
}
