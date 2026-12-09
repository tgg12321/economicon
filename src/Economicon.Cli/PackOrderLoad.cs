// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The load <c>engine:pack-order</c> measures: 200 folder packs, each with a manifest declaring three packs
/// it needs, read and ordered through the one call a game makes to load its content
/// (<see cref="PackSet.Open"/>). The packs are written here, in the scenario's start, and the start is not
/// timed, as the other loads build their world there (<see cref="EntityIdsLoad"/>); a tick reads all 200
/// manifests and puts the packs in load order. Public so the tests and the suite can run it, as
/// <see cref="EntityIdsLoad"/> is.
/// </summary>
public sealed class PackOrderLoad : IDisposable
{
    /// <summary>How many packs a tick reads and orders (goal.md, *Performance*).</summary>
    public const int Packs = 200;

    /// <summary>
    /// How many packs each one declares it needs. The first three cannot have that many before them, and a
    /// pack that needs one loaded after it is a circle rather than an order, so they declare what they can:
    /// none, one and two.
    /// </summary>
    public const int DependenciesPerPack = 3;

    // Named after what wrote it, so a folder left behind by a run that was killed says where it came from.
    private const string FolderPrefix = "economicon-bench-pack-order-";

    // The ID every generated pack is named under: 200 of them sort by the number that follows, so the ID
    // tie-break has an order to give that is not the order the folders were written in.
    private const string IdPrefix = "packorder.p";

    // Any version of the game: the scenario measures reading and ordering, and a pack the running version
    // rules out would be a fault rather than a place in the order.
    private const string EveryGameVersion = "(,)";

    // One state threaded through the whole generation, from a seed of its own, so the 200 manifests are the
    // same bytes on every machine and in every process: a measurement here is of the work a measurement
    // elsewhere did (.claude/rules/determinism.md, on culture-invariant and machine-independent generation).
    private const ulong Seed = 0x5041_434B_4F52_4445;

    private readonly string _root;

    public PackOrderLoad()
    {
        _root = Path.Combine(Path.GetTempPath(), $"{FolderPrefix}{Guid.NewGuid():N}");
        var sources = ImmutableArray.CreateBuilder<string>(Packs);
        var state = Seed;
        for (var pack = 0; pack < Packs; pack++)
        {
            sources.Add(Write(pack, ref state));
        }

        Sources = sources.MoveToImmutable();
    }

    /// <summary>Where the written packs are, one folder each, in the order they were written.</summary>
    public ImmutableArray<string> Sources { get; }

    /// <summary>
    /// How many packs the ticks run so far put in load order; none until one has run. A tick orders all 200
    /// or throws, so the count says which ticks really ran: nothing in the loop can be dropped while it is
    /// read after the pass.
    /// </summary>
    public long PacksOrdered { get; private set; }

    /// <summary>Reads the 200 manifests and orders the packs, as a game's own load does.</summary>
    /// <exception cref="InvalidOperationException">
    /// A pack could not be read or ordered. A faulted set has no load order, so a tick measuring one would
    /// measure the fault path instead of the work (<see cref="PackSet.Packs"/>).
    /// </exception>
    public void RunTick()
    {
        using var set = PackSet.Open(Sources);
        if (!set.Ok)
        {
            throw new InvalidOperationException(
                $"The benchmark's own packs under '{_root}' did not load: {set.Errors[0]}");
        }

        PacksOrdered += set.Packs.Length;
    }

    /// <summary>Removes the packs this load wrote.</summary>
    public void Dispose()
    {
        // A recursive delete cannot be undone, so it runs only on a path this class made: under the
        // machine's temporary folder, named with this class's own prefix (CLAUDE.md, on deleting files).
        var mine = Path.Combine(Path.GetTempPath(), FolderPrefix);
        if (!_root.StartsWith(mine, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Not deleting '{_root}': it is not a folder this load wrote.");
        }

        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    // The manifest of one pack, written as a modder writes one: the three required fields and the packs it
    // needs. Line feeds and the invariant culture throughout, so the file is the same bytes everywhere.
    private string Write(int pack, ref ulong state)
    {
        var folder = Path.Combine(_root, Number(pack));
        Directory.CreateDirectory(folder);
        var manifest = new StringBuilder()
            .Append("{\n  \"id\": \"").Append(Id(pack)).Append("\",\n")
            .Append("  \"version\": \"1.0.0\",\n")
            .Append("  \"gameVersions\": \"").Append(EveryGameVersion).Append("\",\n")
            .Append("  \"dependencies\": [");
        var dependencies = Needs(pack, ref state);
        for (var need = 0; need < dependencies.Length; need++)
        {
            manifest.Append(need == 0 ? "\"" : ", \"").Append(Id(dependencies[need])).Append('"');
        }

        manifest.Append("]\n}\n");
        File.WriteAllText(
            Path.Combine(folder, PackManifest.FileName),
            manifest.ToString(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return folder;
    }

    // Which packs one pack needs: three that came before it, from where the generator points, so most packs
    // follow a dependency and the packs nothing drew are placed by the ID tie-break. Three in a row from
    // there are three different packs for every pack past the third, which is why nothing has to be drawn
    // twice to keep them apart.
    private static int[] Needs(int pack, ref ulong state)
    {
        state = LoadGenerator.Next(state);
        if (pack < DependenciesPerPack)
        {
            // The first three need what there is before them, which cannot be three.
            var before = new int[pack];
            for (var need = 0; need < before.Length; need++)
            {
                before[need] = need;
            }

            return before;
        }

        // The generator's high bits are the ones worth drawing from (LoadGenerator).
        var first = (int)((state >> 33) % (ulong)pack);
        return [first, (first + 1) % pack, (first + 2) % pack];
    }

    private static string Id(int pack) => IdPrefix + Number(pack);

    // Three digits, so 200 IDs sort in the order the numbers do and a folder name says which pack it holds.
    private static string Number(int pack) => pack.ToString("000", CultureInfo.InvariantCulture);
}
