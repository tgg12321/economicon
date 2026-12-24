// SPDX-License-Identifier: AGPL-3.0-only
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The thread a text or interface scene hands its glyph work to. What the scenes' allocation tests measure is
/// the bytes this thread reports (<see cref="TextWorkThread.BytesAllocated"/>), so the thread's own waiting
/// must cost nothing: a frame path that allocates nothing still reads as allocating if the wake mechanism
/// does it instead.
/// </summary>
[TestFixture]
public sealed class TextWorkThreadTests
{
    // Enough passes that the thread is parked and woken again many times over, each park being a wait the
    // thread must come out of.
    private const int Passes = 64;

    [Test]
    public void BytesAllocated_OverPassesThatAllocateNothing_StaysWhereTheFirstPassLeftIt()
    {
        var passes = 0;
        using var work = new TextWorkThread(() => passes++);
        RunOnePass(work);
        var afterTheFirstPass = work.BytesAllocated;

        RunPasses(work, Passes);

        Assert.Multiple(() =>
        {
            Assert.That(
                work.BytesAllocated - afterTheFirstPass,
                Is.Zero,
                "the bytes the glyph thread reports over passes that allocate nothing themselves");
            Assert.That(passes, Is.EqualTo(Passes + 1), "every pass asked for ran");
            Assert.That(work.Failure, Is.Null);
        });
    }

    private static void RunPasses(TextWorkThread work, int passes)
    {
        for (var pass = 0; pass < passes; pass++)
        {
            RunOnePass(work);
        }
    }

    private static void RunOnePass(TextWorkThread work)
    {
        work.Wake();
        work.WaitForThePassAskedFor();
    }
}
