// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A save of the world at the size <c>econ bench</c> runs it goes out to bytes and comes back the same
/// state: tens of megabytes over more than a hundred chunks, where the committed round trips use worlds of
/// a chunk or two and the bench pass writes its bytes to nowhere
/// (work/m2-saves/goal.md, Continuing a loaded world).
/// </summary>
/// <remarks>
/// The bug this catches is one that only many chunks show: a chunk written or read in the wrong order, one
/// left out at the end of a store or at a chunk boundary, or an index entry that overflows the counter it is
/// held in. A world of one chunk round-trips through all of that without touching it.
/// </remarks>
// One at a time: the fixture holds two worlds of this size and the save's bytes beside them.
[NonParallelizable]
[Category("Slow")]
public class FullSizeSaveRoundTripTests
{
    /// <summary>
    /// Fewer chunks than this and the save would not exercise the chunking at all. The autosave-load world
    /// comes to 282 of them, so the bar is set well below that rather than at it: a save whose size moves
    /// with a module is still a save of many chunks.
    /// </summary>
    private const int ManyChunks = 100;

    [Test]
    public void Load_OfASaveOfTheFullSizedWorld_GivesBackTheSameStateOverManyChunks()
    {
        using var saving = new FullSizeAutosaveLoadHost(threads: 8);
        var saved = saving.BuildAndFill();
        var snapshot = WorldSnapshot.Of(saved);
        var bytes = Saves.BytesOf(
            snapshot, Saves.ModulesOf(saved), SavedStoreVersion.AllOf(saved), session: null);
        using var loading = new FullSizeAutosaveLoadHost(threads: 8);
        var into = loading.BuildAndFill();

        using var from = new MemoryStream(bytes, writable: false);
        var load = new SaveLoad(from, into, Saves.Limits);
        load.ReadTheSave();
        var chunks = load.Progress.TotalChunks;
        load.RestoreTheWorld();

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"save {bytes.Length:N0} bytes of {StoreBytesOf(snapshot):N0} uncompressed over {chunks:N0} chunks"));
        Assert.Multiple(() =>
        {
            Assert.That(chunks, Is.GreaterThan(ManyChunks), "the chunks the save was written over");
            Assert.That(WorldLook.StateHashOf(into), Is.EqualTo(saved.FinalStateHash()), "the state loaded");
            Assert.That(into.Tick, Is.EqualTo(saved.Tick), "the tick loaded");
        });
    }

    // What the chunks carry: the stores as they stand, before the writer compresses them.
    private static long StoreBytesOf(WorldSnapshot snapshot)
    {
        var bytes = 0L;
        for (var store = 0; store < snapshot.StoreCount; store++)
        {
            bytes += snapshot.GetStore(store).Bytes.Length;
        }

        return bytes;
    }
}
