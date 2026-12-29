// SPDX-License-Identifier: AGPL-3.0-only
using NUnit.Framework;

namespace Mercator.Cli.Tests;

/// <summary>
/// The thread a scene hands its heavy work to - glyphs for a text or interface scene, a record for every cell
/// for the planet. What the scenes' allocation tests measure is the bytes this thread reports
/// (<see cref="SceneWorkThread.BytesAllocated"/>), so the thread's own waiting must cost nothing: a frame path
/// that allocates nothing still reads as allocating if the wake mechanism does it instead.
/// </summary>
[TestFixture]
public sealed class SceneWorkThreadTests
{
    // Enough passes that the thread is parked and woken again many times over, each park being a wait the
    // thread must come out of.
    private const int Passes = 64;

    [Test]
    public void BytesAllocated_OverPassesThatAllocateNothing_StaysWhereTheFirstPassLeftIt()
    {
        var passes = 0;
        using var work = new SceneWorkThread(SceneWorkThread.GlyphWork, () => passes++);
        RunOnePass(work);
        var afterTheFirstPass = work.BytesAllocated;

        RunPasses(work, Passes);

        Assert.Multiple(() =>
        {
            Assert.That(
                work.BytesAllocated - afterTheFirstPass,
                Is.Zero,
                "the bytes the work thread reports over passes that allocate nothing themselves");
            Assert.That(passes, Is.EqualTo(Passes + 1), "every pass asked for ran");
            Assert.That(work.Failure, Is.Null);
            Assert.That(work.PassFinished, Is.True, "the pass last asked for, read without waiting for it");
        });
    }

    private static void RunPasses(SceneWorkThread work, int passes)
    {
        for (var pass = 0; pass < passes; pass++)
        {
            RunOnePass(work);
        }
    }

    private static void RunOnePass(SceneWorkThread work)
    {
        work.Wake();
        work.WaitForThePassAskedFor();
    }
}
