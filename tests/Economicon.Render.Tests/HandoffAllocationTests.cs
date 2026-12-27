// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

/// <summary>
/// What handing work to the upload thread costs in memory: nothing on the thread handing it over, and nothing
/// on the upload thread taking it, so a frame that creates a texture, writes rows of one or changes a mesh
/// allocates nothing beyond the thing it is given (work/frame-handoff/goal.md, T5).
/// </summary>
// Allocation is exact only where no other fixture runs beside this one, and one App at a time in a process.
[NonParallelizable]
public class HandoffAllocationTests
{
    private const int UploadBytesPerFrame = 16384;

    // Enough measured rounds that an allocation of a few bytes in a round could not be missed.
    private const int WarmUpRounds = 4;
    private const int MeasuredRounds = 16;

    // Several items a round, so a batch the upload thread takes holds more than one and the reversal that
    // puts a batch back in order is walked over in every measured round.
    private const int ItemsPerRound = 8;

    private static readonly RendererSettings Settings = new(2, 1, UploadBytesPerFrame);

    // The smallest texture there is: what a round creates has to be small enough that the upload thread keeps
    // up with the rounds, and its pixels are the same four bytes every time.
    private static readonly byte[] OnePixel = [1, 2, 3, 255];

    private App _app = null!;
    private JsonLinesLog _log = null!;

    [SetUp]
    public void SetUp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
    }

    [TearDown]
    public void TearDown()
    {
        _log.Dispose();
        _app.Dispose();
    }

    // The handoff itself: items carry the link they are queued by, so handing one over, taking a batch and
    // finishing with it allocate nothing at all, however many rounds go through it.
    [Test]
    public void Add_RoundAfterRoundOfItemsTakenAndFinished_AllocatesNothing()
    {
        var handoff = new UploadHandoff<Waiting>();
        var items = new Waiting[ItemsPerRound];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = new Waiting(item);
        }

        var finished = 0;
        var inTheOrderTheyWereHandedOver = true;
        var allocated = Allocation.Measure(WarmUpRounds, MeasuredRounds, _ =>
        {
            foreach (var item in items)
            {
                handoff.Add(item);
            }

            handoff.Take();
            while (handoff.Next is { } next)
            {
                inTheOrderTheyWereHandedOver &= next.Number == finished % ItemsPerRound;
                finished++;
                handoff.Finished(next);
            }
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(finished, Is.EqualTo((WarmUpRounds + MeasuredRounds) * ItemsPerRound),
                "every item handed over must have come back out of the handoff");
            Assert.That(inTheOrderTheyWereHandedOver, Is.True);
            Assert.That(handoff.AnythingWaiting, Is.False);
        });
    }

    // Creating a texture inside a frame costs the frame thread the texture it is given and nothing else: the
    // hand-over to the upload thread adds no byte to it, and the upload thread allocates none staging them.
    [Test]
    public void CreateTexture_DuringFrameAfterFrame_AllocatesOnlyTheTextureAndNothingOnTheUploadThread()
    {
        using var renderer = new Renderer(_app, Settings, _log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        var madeWithNoHandoff = new Texture[WarmUpRounds + MeasuredRounds];
        var handedOver = new Texture[WarmUpRounds + MeasuredRounds];

        // The same texture made with no renderer to hand it to, which is what creating one has to cost. These
        // are nobody's to release: no upload thread ever takes their pixels, so the device frees them.
        var theTextureItself = Allocation.Measure(WarmUpRounds, MeasuredRounds,
            round => madeWithNoHandoff[round] = new Texture(_app, 1, 1, OnePixel));

        var inAFrame = Allocation.MeasureEveryThread(
            WarmUpRounds,
            MeasuredRounds,
            round =>
            {
                renderer.BeginFrame(target, default, 1);
                handedOver[round] = renderer.CreateTexture(1, 1, OnePixel);
                renderer.EndFrame();
            },
            () => renderer.BytesTheUploadThreadAllocated);

        Uploads.Finish(renderer, target, handedOver);
        Assert.Multiple(() =>
        {
            Assert.That(inAFrame.OnTheCallingThread, Is.EqualTo(theTextureItself), "the frame thread");
            Assert.That(inAFrame.OnOtherThreads, Is.Zero, "the upload thread");
            Assert.That(Array.TrueForAll(handedOver, texture => texture.IsReady), Is.True,
                "every texture created in a frame must have reached the GPU");
            Assert.That(Array.TrueForAll(madeWithNoHandoff, texture => !texture.IsReady), Is.True,
                "a texture handed to nobody must have reached nothing, or the two measurements differ in what they did");
        });

        foreach (var texture in handedOver)
        {
            texture.Dispose();
        }
    }

    // An item of the handoff's own, so what is measured is the queue and not a texture or a mesh.
    private sealed class Waiting : IWaitingToUpload<Waiting>
    {
        internal Waiting(int number) => Number = number;

        internal int Number { get; }

        public Waiting? NextWaitingToUpload { get; set; }
    }
}
