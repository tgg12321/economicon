// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ inspect &lt;snapshot&gt;</c> says about a snapshot file with no query: its tick, its stores,
/// its chunks and its ID table's sections, bounded (.claude/rules/visibility.md). The world is the stand-in
/// mod's, so what the summary shows of it is what it shows of any mod's.
/// </summary>
public class InspectSummaryTests
{
    private const int Ok = 0;

    /// <summary>Ticks enough for the mod's own systems to have written every one of its stores.</summary>
    private const int FewTicks = 4;

    /// <summary>
    /// The chunk the snapshot is written in: the mod's whole world is under a thousand bytes of state, so a
    /// chunk this size writes it in several and the summary has more than one chunk to list.
    /// </summary>
    private const int ChunkSizeBytes = 256;

    /// <summary>The stores of a world of the mod's modules, in the order a snapshot keeps them.</summary>
    private static readonly string[] TheModsStoresAndTheEngines =
    [
        "engine:entity-ids",
        "engine:tunables",
        "testmod:desk",
        "testmod:floor",
        "testmod:order",
        "testmod:stock",
        "testmod:tally",
    ];

    [Test]
    public void Inspect_OfASnapshot_PrintsItsTickItsStoresItsChunksAndItsIdSections()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary(["inspect", path], out var output, out var error);

        Assert.That(error, Is.Empty);
        Assert.That(code, Is.EqualTo(Ok));
        Assert.That(output, Does.Contain($"tick {FewTicks}"), output);
        Assert.That(output, Does.Contain($"{TheModsStoresAndTheEngines.Length} stores"), output);
        foreach (var store in TheModsStoresAndTheEngines)
        {
            Assert.That(output, Does.Contain(store), output);
        }

        Assert.That(output, Does.Contain("chunks"), output);
        Assert.That(output, Does.Contain("engine:stores"), output);
    }

    [Test]
    public void Inspect_OfASnapshotWithJson_PrintsTheSummaryItPrintsAsText()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary(["inspect", path, "--json"], out var output, out var error);

        Assert.That(error, Is.Empty);
        Assert.That(code, Is.EqualTo(Ok));
        Assert.That(output, Does.EndWith("}\n").And.Not.Contain("\r"), output);
        Golden.Verify(output, "InspectSummary");
    }

    [Test]
    public void Inspect_WithALimitAndAStart_PrintsThatPageOfEachListWithWhatItHoldsInAll()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary(["inspect", path, "--limit", "2", "--from", "5"], out var output, out var error);

        Assert.That(error, Is.Empty);
        Assert.That(code, Is.EqualTo(Ok));
        Assert.That(output, Does.Contain("7 stores (showing 6 to 7)"), output);
        Assert.That(output, Does.Contain("5 testmod:stock"), output);
        Assert.That(output, Does.Contain("6 testmod:tally"), output);
        Assert.That(output, Does.Not.Contain("engine:entity-ids"), output);

        // One ID section, so a page starting at the sixth entry of it lists none and says how many it passed.
        Assert.That(output, Does.Contain("1 ID section (none shown, 5 passed over)"), output);
    }

    private static string TheSnapshotOfTheModsWorld(SnapshotFolder folder)
    {
        using var run = new ModWorld();
        run.Advance(FewTicks);
        return folder.Write("world.snapshot", run.World, ChunkSizeBytes);
    }

    private static int TheBinary(string[] args, out string output, out string error)
    {
        var written = new StringWriter();
        var problems = new StringWriter();
        var code = Program.Run(args, written, problems);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }
}
