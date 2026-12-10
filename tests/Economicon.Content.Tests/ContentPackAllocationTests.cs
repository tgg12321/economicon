// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What reading one file of a pack costs the heap. A load reads a manifest of a few hundred bytes for every
/// pack a player has, so a buffer sized for the largest file a pack may hold is waste every file read pays
/// (work/m3-content-packs/progress.md, T12).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class ContentPackAllocationTests
{
    private const string Pack = "testpack";

    private const int WarmUpRuns = 20;

    private const int MeasuredRuns = 50;

    // Well under the 64 KB chunk a read copies through and well over what the rest of a read costs: the file
    // handle and the buffer the bytes themselves are kept in are a few kilobytes for a file this size. A read
    // that allocated a chunk of its own would be over this by four times.
    private const long WellUnderAChunk = 16 * 1024;

    private const string AManifest =
        """
        {
          "id": "testpack",
          "version": "1.0.0",
          "gameVersions": "(,)"
        }
        """;

    [Test]
    public void Read_ASmallFileOverAndOver_AllocatesNoChunkBufferOfItsOwn()
    {
        using var folder = TestFolder.Create();
        folder.Write(PackManifest.FileName, AManifest);
        var opened = FolderPack.Open(Pack, folder.Path);
        Assert.That(opened.Error, Is.Null, "expected no fault but got one");
        var pack = opened.Pack!;

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => ReadTheManifest(pack));

        Assert.That(bytes / MeasuredRuns, Is.LessThan(WellUnderAChunk));
    }

    private static void ReadTheManifest(ContentPack pack)
    {
        var read = pack.Read(PackManifest.FileName);
        if (read.Error is not null)
        {
            throw new InvalidOperationException(read.Error.ToString());
        }
    }
}
