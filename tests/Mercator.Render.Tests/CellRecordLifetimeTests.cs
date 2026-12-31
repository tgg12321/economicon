// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

/// <summary>
/// The whole life of a set of per-cell records when its replacements are prepared off the thread that draws:
/// letting a set go at any moment of a hand-over, shutting the renderer down under one, what steady replacing
/// costs in memory on each of the three threads it runs on, and what a round of making, replacing and
/// disposing a set leaves behind (work/cell-records-off-frame/goal.md, T5).
/// </summary>
// One App at a time in a process, and allocation is exact only where no other fixture runs beside this one.
[NonParallelizable]
public class CellRecordLifetimeTests
{
    private const int Side = 64;

    private const int UploadBytesPerFrame = 16384;

    private const int BytesPerRecord = CellRecords.BytesPerCell;

    // A set whose replacement cannot be carried in one frame's share of the shared allowance, so every test
    // here drives a hand-over that is still being carried for a frame or two after it was prepared.
    private const int CellsPastOneFrame = (UploadBytesPerFrame / BytesPerRecord) + 1;

    // A bound on an upload thread that never runs, so a test fails rather than hangs.
    // A bound on a thread that never runs, so a test fails rather than hangs.
    private static readonly TimeSpan LongestWaitForAChunk = TimeSpan.FromSeconds(30);

    private const int MostFramesForAReplacement = 256;

    // Rounds of making, replacing and disposing a set, and the cells each holds. Enough rounds that a set
    // kept by the renderer would show as megabytes of managed memory, and few enough to stay in the fast tier.
    private const int Rounds = 16;
    private const int CellsPerRound = 4096;

    // Full replacements measured for their cost in memory, after enough warm-up rounds that no one-off work
    // of the path is still to come.
    private const int WarmUpReplacements = 3;
    private const int MeasuredReplacements = 12;

    // A bound on a thread the operating system has not run yet, so a test fails instead of hanging.
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    // How long a disposal held up by a packing is given to prove it is really waiting. A disposal that does
    // not wait returns in microseconds, so this is far longer than it needs and still costs one test a
    // quarter of a second.
    private static readonly TimeSpan WhileTheDisposalIsHeld = TimeSpan.FromMilliseconds(250);

    private static readonly Rgba ClearColour = new(32, 64, 128, 255);

    private App _app = null!;
    private JsonLinesLog _log = null!;

    [OneTimeSetUp]
    public void CreateTheAppAndTheLog()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        }
        catch
        {
            DisposeTheLogAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        try
        {
            _log?.Dispose();
        }
        finally
        {
            _app?.Dispose();
        }
    }

    // Letting a set go while another thread is still reading the records out of it would free the buffers
    // that thread is about to write into, so the set refuses and says what to run instead. It is still whole
    // afterwards: the hand-over it was holding arrives and the set lets go cleanly once it has.
    [Test]
    public void Dispose_WhileAHandOverIsBeingPrepared_RefusesItAndTheSetStillTakesTheHandOver()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        var records = Carry(renderer, target, CellsPastOneFrame);
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        renderer.BeforeRecordPacking = () =>
        {
            held.Set();
            release.Wait(LongestWait);
        };

        records.ReplaceOffTheFrame(new CellRecord[CellsPastOneFrame]);
        Assert.That(held.Wait(LongestWait), Is.True, "the hand-over was never prepared");
        var refused = Assert.Throws<InvalidOperationException>(records.Dispose);

        release.Set();
        CarryTheReplacement(renderer, target, records);

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("Run frames"));
            Assert.That(records.Refusal, Is.Null, "the hand-over itself was refused");
            Assert.That(records.IsReady, Is.True, "the hand-over never arrived");
        });
        Assert.That(records.Dispose, Throws.Nothing);
    }

    // The same moment one step later: the records are packed and the upload thread is carrying them, so the
    // buffer they are being written into must not be released under it either.
    [Test]
    public void Dispose_WhileAHandOverIsStillBeingCarried_RefusesItAndTheSetStillTakesTheHandOver()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        var records = Carry(renderer, target, CellsPastOneFrame);

        records.ReplaceOffTheFrame(new CellRecord[CellsPastOneFrame]);
        Assert.That(
            SpinWait.SpinUntil(() => !records.IsPreparing, LongestWait),
            Is.True,
            "the hand-over never finished being prepared");
        var stillCarried = records.IsReplacing;
        var refused = Assert.Throws<InvalidOperationException>(records.Dispose);

        CarryTheReplacement(renderer, target, records);

        Assert.Multiple(() =>
        {
            Assert.That(stillCarried, Is.True, "the records had already arrived, so no carry was interrupted");
            Assert.That(refused!.Message, Does.Contain("Run frames"));
            Assert.That(records.IsReady, Is.True, "the hand-over never arrived");
        });
        Assert.That(records.Dispose, Throws.Nothing);
    }

    // Once the hand-over has arrived there is nothing left to interrupt: the set lets its buffers go, says so
    // to whoever asks it for anything afterwards, and being let go a second time changes nothing.
    [Test]
    public void Dispose_OnceAHandOverHasArrived_LetsTheSetGoAndRefusesEverythingAfterwards()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        var records = Carry(renderer, target, CellsPastOneFrame);

        records.ReplaceOffTheFrame(new CellRecord[CellsPastOneFrame]);
        CarryTheReplacement(renderer, target, records);

        Assert.That(records.Dispose, Throws.Nothing);
        Assert.Multiple(() =>
        {
            Assert.That(
                () => records.ReplaceOffTheFrame(new CellRecord[CellsPastOneFrame]),
                Throws.InstanceOf<ObjectDisposedException>());
            Assert.That(records.Dispose, Throws.Nothing, "letting the set go a second time");
        });
    }

    // Shutting the renderer down under a hand-over that is still being prepared: the disposal waits for the
    // packing thread, so that thread never writes into a buffer the shutdown has freed and never hands the
    // upload thread work after it has stopped. Nothing may be handed over once the disposal has returned.
    [Test]
    public void Dispose_OfTheRendererWhileAHandOverIsBeingPrepared_WaitsForThePackingThread()
    {
        var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        var records = Carry(renderer, target, CellsPastOneFrame);
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        renderer.BeforeRecordPacking = () =>
        {
            held.Set();
            release.Wait(LongestWait);
        };

        records.ReplaceOffTheFrame(new CellRecord[CellsPastOneFrame]);
        Assert.That(held.Wait(LongestWait), Is.True, "the hand-over was never prepared");
        var closing = new Thread(renderer.Dispose) { Name = "mercator:test-dispose" };
        closing.Start();

        var returnedWhileHeld = closing.Join(WhileTheDisposalIsHeld);
        release.Set();
        var returned = closing.Join(LongestWait);

        Assert.Multiple(() =>
        {
            Assert.That(returnedWhileHeld, Is.False, "the disposal did not wait for the thread packing the records");
            Assert.That(returned, Is.True, "disposing the renderer under a hand-over did not return");
            Assert.That(records.IsPreparing, Is.False, "the set was left preparing after the disposal returned");
            Assert.That(
                () => records.ReplaceOffTheFrame(new CellRecord[CellsPastOneFrame]),
                Throws.InstanceOf<ObjectDisposedException>(),
                "a hand-over was taken after the renderer had stopped");
        });
        Assert.That(records.Dispose, Throws.Nothing);
    }

    // Steady replacing is what the goal's own scene does all run long, and a garbage collection anywhere in
    // it is a hitch. Each of the three threads the path runs on is read on its own, so a byte allocated on
    // the pool thread that packs cannot hide behind a frame thread that allocated none
    // (.claude/rules/performance.md).
    [Test]
    public void ReplaceOffTheFrame_FullReplacementAfterFullReplacement_AllocatesNothingOnAnyOfTheThreeThreads()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, CellsPastOneFrame);
        var handedOver = new CellRecord[CellsPastOneFrame];
        for (var round = 0; round < WarmUpReplacements; round++)
        {
            records.ReplaceOffTheFrame(handedOver);
            CarryTheReplacement(renderer, target, records);
        }

        // The other two threads are read first, so what reading them costs this thread falls outside its own
        // two readings (Mercator.Testing.Allocation.MeasureEveryThread).
        var uploadThreadBefore = renderer.BytesTheUploadThreadAllocated;
        var packingBefore = renderer.BytesPackingRecordsAllocated;
        // Nothing but the measured rounds may stand between the two readings of this thread, an assertion
        // least of all: a constraint NUnit builds is memory the path never asked for.
        var everyOneArrived = true;
        var frameThreadBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < MeasuredReplacements; round++)
        {
            records.ReplaceOffTheFrame(handedOver);
            everyOneArrived &= CarryUntilItArrives(renderer, target, records);
        }

        var onTheFrameThread = GC.GetAllocatedBytesForCurrentThread() - frameThreadBefore;
        var onThePackingThread = renderer.BytesPackingRecordsAllocated - packingBefore;
        var onTheUploadThread = renderer.BytesTheUploadThreadAllocated - uploadThreadBefore;

        Assert.Multiple(() =>
        {
            Assert.That(onTheFrameThread, Is.Zero, "the thread that draws");
            Assert.That(onTheUploadThread, Is.Zero, "the upload thread");
            Assert.That(onThePackingThread, Is.Zero, "the thread that prepares");
            Assert.That(everyOneArrived, Is.True, "a measured replacement never reached the GPU");
        });
    }

    // A game that rebuilds its world makes and lets go of set after set, so nothing of a set may outlive it:
    // a renderer still holding a disposed set's records would grow by its megabytes every round, and its
    // upload thread would be left with a journey nothing will ever finish.
    [Test]
    public void CreateCellRecords_RoundAfterRoundOfMakingReplacingAndDisposing_LeavesTheRendererHoldingNothing()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        var handedOver = new CellRecord[CellsPerRound];
        Round(renderer, target, handedOver);

        var held = GC.GetTotalMemory(forceFullCollection: true);
        for (var round = 0; round < Rounds; round++)
        {
            Round(renderer, target, handedOver);
        }

        var grewBy = GC.GetTotalMemory(forceFullCollection: true) - held;

        Assert.Multiple(() =>
        {
            Assert.That(
                grewBy,
                Is.LessThan(CellsPerRound * BytesPerRecord),
                $"the renderer grew by {grewBy} bytes over {Rounds} rounds; one round's records are "
                + $"{CellsPerRound * BytesPerRecord} bytes");
            Assert.That(
                renderer.Uploads.AnythingWaitingToStage,
                Is.False,
                "a journey of a disposed set was left waiting for the upload thread");
        });
    }

    // One round of a game's world being rebuilt: a set made, replaced off the frame once, and let go.
    private static void Round(Renderer renderer, OffscreenTarget target, CellRecord[] handedOver)
    {
        using var records = renderer.CreateCellRecords(handedOver);
        CarryTheReplacement(renderer, target, records);
        records.ReplaceOffTheFrame(handedOver);
        CarryTheReplacement(renderer, target, records);
    }

    private Renderer NewRenderer() => new(
        _app,
        new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame: 1, UploadBytesPerFrame),
        _log);

    // A set whose records have all reached the GPU, which is where every test here starts.
    private static CellRecords Carry(Renderer renderer, OffscreenTarget target, int cells)
    {
        var made = renderer.CreateCellRecords(new CellRecord[cells]);
        CarryTheReplacement(renderer, target, made);
        Assert.That(made.IsReady, Is.True, "the set's own records never reached the GPU");
        return made;
    }

    private static void CarryTheReplacement(Renderer renderer, OffscreenTarget target, CellRecords records) =>
        Assert.That(
            CarryUntilItArrives(renderer, target, records), Is.True, "the replacement never reached the GPU");

    // Runs empty frames until the records on their way have all arrived, which is what frees the staging
    // blocks the upload thread copies them through. Allocates nothing itself, so a measurement of what
    // replacing costs can run it between its two readings.
    private static bool CarryUntilItArrives(Renderer renderer, OffscreenTarget target, CellRecords records)
    {
        // Only frames that could have carried something are counted: one run while the pool is still packing,
        // or before the upload thread has staged anything, says how late the machine ran those threads.
        var started = Stopwatch.GetTimestamp();
        for (var frame = 0; frame < MostFramesForAReplacement && records.IsReplacing;)
        {
            frame += records.IsPreparing && Stopwatch.GetElapsedTime(started) < LongestWaitForAChunk ? 0 : 1;
            if (!renderer.WaitUntilATextureChunkIsStaged(LongestWaitForAChunk))
            {
                return false;
            }

            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }

        return !records.IsReplacing;
    }
}
