// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

// Apart from the fixtures that run in parallel: the hold is let go of by a timer, and a timer's callback needs
// a thread-pool thread. The fixtures beside this one can be using every one of them - on Windows each program
// one of them runs keeps two for as long as it runs - and the callback then came after the window Dispose
// waits, which took CI's Windows gate down twice (work/m1-ci-hash-compare/progress.md, *The Windows gate and
// the timer that fired late*).
[NonParallelizable]
[Category("Slow")]
public class ScratchFolderTests
{
    // Long enough that the folder is still held when Dispose starts waiting, well inside the window it waits.
    private static readonly TimeSpan BeforeTheHoldIsReleased = TimeSpan.FromMilliseconds(200);

    [Test]
    public void Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing()
    {
        var folder = ScratchFolder.Create();
        var hold = HeldFolder.Take(folder);
        using var releasing = new Timer(_ => hold.Dispose(), state: null, BeforeTheHoldIsReleased, Timeout.InfiniteTimeSpan);

        Assert.That(
            folder.Dispose,
            Throws.Nothing,
            "A folder still held for a moment after the process that was in it has gone - what Windows does to a killed build's working directory - must still be removed.");
        Assert.That(folder.Root, Does.Not.Exist);
    }

    [Test]
    public void Dispose_OfAFolderThatStaysHeld_Throws()
    {
        var folder = ScratchFolder.Create();
        var hold = HeldFolder.Take(folder);
        try
        {
            Assert.That(
                folder.Dispose,
                Throws.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>(),
                "A folder held for good must still fail: a swallowed failure would leave it behind in silence.");
        }
        finally
        {
            hold.Dispose();
            folder.Dispose();
        }
    }
}
