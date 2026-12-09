// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

// Every result a world ever has comes out of these five files: a draw, the key of a namespaced ID, an entity
// ID and the order an allocator hands them out in. A float or a double among them is a number whose last bits
// a CPU, a compiler or a JIT may decide for itself, and a System.Random is a sequence .NET does not promise to
// keep between versions - either one and two machines running the same save are playing two different games.
// Economicon.Core is tier L, so System.Math and System.Random are already build errors in it
// (quality/BannedSymbols.Sim.txt, proved by SimBannedCallTests); the three floating-point keywords are not,
// and this test is what bans them here.
public class NoFloatingPointOrSystemRandomInRandomAndIdsTests
{
    private const string DrawsFromSystemRandom = """
        namespace Scratch;

        public static class Draw
        {
            public static int Next() => new Random(1).Next();
        }
        """;

    private const string OnlyTalksAboutRandomInCommentsAndText = """
        // Never System.Random: .NET does not promise its sequence between versions.
        /// <summary>A draw, which is never a Random.</summary>
        public static string Banned => "System.Random and a new Random() in text, not in code";
        """;

    private static readonly string[] TheDrawOnLineFive =
        ["Draw.cs:5: public static int Next() => new Random(1).Next();"];

    private static readonly string[] TheFiveSourceFiles =
    [
        "EntityId.cs",
        "EntityIdAllocator.cs",
        "NamespacedId.cs",
        "RandomSource.cs",
        "WorldSeed.cs",
    ];

    [Test]
    public void RandomAndIdSources_NameNoFloatingPointAndNoSystemRandom()
    {
        var uses = RandomAndIdSources.NumbersTheEngineCannotRepeat();

        Assert.That(
            uses,
            Is.Empty,
            "A number the engine cannot repeat on every machine reaches a draw, an ID or the allocator:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, uses));
    }

    [Test]
    public void RandomAndIdSources_AreFoundByTheDeclarationRatherThanListed()
    {
        Assert.That(RandomAndIdSources.Paths.Select(Path.GetFileName), Is.EqualTo(TheFiveSourceFiles));
    }

    [Test]
    public void In_ASourceThatDrawsFromSystemRandom_NamesTheFileTheLineAndTheCode()
    {
        var uses = SystemRandomUse.In("Draw.cs", DrawsFromSystemRandom);

        Assert.That(uses.Select(use => use.ToString()), Is.EqualTo(TheDrawOnLineFive));
    }

    [Test]
    public void In_ASourceThatOnlyTalksAboutRandomInCommentsAndText_FindsNothing()
    {
        Assert.That(SystemRandomUse.In("Banned.cs", OnlyTalksAboutRandomInCommentsAndText), Is.Empty);
    }
}
