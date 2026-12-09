// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The load <c>engine:pack-order</c> measures: 200 folder packs, each with a manifest declaring three packs
/// it needs, read and ordered through the one call a game makes to load its content
/// (<see cref="PackSet.Open"/>). The packs live in one folder of the machine, written the first time and read
/// by every pass after that, so a pass reads mod files that have been on the disk as a player's have; a pass
/// that had to write them says so (<see cref="Produced"/>). Checking and writing happen in the scenario's
/// start, which is not timed, as the other loads build their world there (<see cref="EntityIdsLoad"/>); a
/// tick reads all 200 manifests and puts the packs in load order. Public so the tests and the suite can run
/// it, as <see cref="EntityIdsLoad"/> is.
/// </summary>
public sealed class PackOrderLoad
{
    /// <summary>How many packs a tick reads and orders (goal.md, *Performance*).</summary>
    public const int Packs = 200;

    /// <summary>
    /// How many packs each one declares it needs. The first three cannot have that many before them, and a
    /// pack that needs one loaded after it is a circle rather than an order, so they declare what they can:
    /// none, one and two.
    /// </summary>
    public const int DependenciesPerPack = 3;

    // Named after what writes it, so a folder found on a machine says where it came from, and the same name
    // on every run: one open of a file this machine wrote a second ago costs five times one of a file that
    // has been on the disk, so a pass that wrote its own packs measures the virus scanner reading them
    // rather than the load (progress.md, T13; questions.md, Q2). A test's folder carries the same prefix,
    // which is what the load will delete under (CLAUDE.md, on deleting files).
    private const string FolderPrefix = "economicon-bench-pack-order";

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

    // No byte-order mark and line feeds throughout, so a manifest is the same bytes everywhere and the bytes
    // on the disk can be compared with the bytes the load would write.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The machine's one bench fixture: the packs every pass of the scenario reads.</summary>
    public PackOrderLoad()
        : this(Path.Combine(Path.GetTempPath(), FolderPrefix))
    {
    }

    /// <summary>
    /// The same 200 packs in <paramref name="folder"/>, for a test that must not write over the fixture a
    /// measurement on this machine reads.
    /// </summary>
    /// <param name="folder">
    /// Where the packs are. Writing them removes whatever is there, so it must be a folder of this load's
    /// own: under the machine's temporary folder, named with the fixture's prefix.
    /// </param>
    public PackOrderLoad(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        // A recursive delete cannot be undone, so the path is checked here, before anything is written or
        // removed: the machine's temporary folder and this class's own prefix (CLAUDE.md, on deleting files).
        // Resolved first, so a path that climbs back out of that folder is refused rather than spelled past
        // the check.
        var mine = Path.Combine(Path.GetTempPath(), FolderPrefix);
        var full = Path.GetFullPath(folder);
        if (!full.StartsWith(mine, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"The load writes and removes its packs, so '{folder}' must be a folder of its own, under "
                    + $"'{mine}'.",
                nameof(folder));
        }

        Folder = full;
        var manifests = Manifests();
        WrotePacks = !AlreadyWritten(manifests);
        if (WrotePacks)
        {
            WritePacks(manifests);
        }

        var sources = ImmutableArray.CreateBuilder<string>(Packs);
        for (var pack = 0; pack < Packs; pack++)
        {
            sources.Add(Path.Combine(Folder, Number(pack)));
        }

        Sources = sources.MoveToImmutable();
    }

    /// <summary>The folder the packs are read from, one folder for each pack inside it.</summary>
    public string Folder { get; }

    /// <summary>Where the packs are, one folder each, in the order they were written.</summary>
    public ImmutableArray<string> Sources { get; }

    /// <summary>
    /// Whether this load had to write the packs rather than read the ones already there. A pass that wrote
    /// them read files written seconds earlier, which on a PC with a virus scanner in the path costs about
    /// five times as much per open, so its time is not the load's (progress.md, T13).
    /// </summary>
    public bool WrotePacks { get; }

    /// <summary>
    /// How many packs the ticks run so far put in load order; none until one has run. A tick orders all 200
    /// or throws, so the count says which ticks really ran: nothing in the loop can be dropped while it is
    /// read after the pass.
    /// </summary>
    public long PacksOrdered { get; private set; }

    /// <summary>
    /// What the pass produced, as its report line says it: the packs its ticks ordered, and whether this
    /// pass had to write them first.
    /// </summary>
    public string Produced => FormattableString.Invariant(
        $"{PacksOrdered} packs ordered{(WrotePacks ? ", packs written by this pass" : string.Empty)}");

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
                $"The benchmark's own packs under '{Folder}' did not load: {set.Errors[0]}");
        }

        PacksOrdered += set.Packs.Length;
    }

    /// <summary>
    /// The 200 manifests as the bytes they are written and compared as. A modder's own manifest: the three
    /// required fields and the packs it needs.
    /// </summary>
    private static ImmutableArray<byte[]> Manifests()
    {
        var manifests = ImmutableArray.CreateBuilder<byte[]>(Packs);
        var state = Seed;
        for (var pack = 0; pack < Packs; pack++)
        {
            manifests.Add(Manifest(pack, ref state));
        }

        return manifests.MoveToImmutable();
    }

    private static byte[] Manifest(int pack, ref ulong state)
    {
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
        return Utf8.GetBytes(manifest.ToString());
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

    // Whether the folder already holds these very packs: the 200 pack folders and nothing else beside them,
    // one manifest in each, the same bytes. Reading 200 files that are already there costs about 5 ms and
    // happens in the start, which is not timed; anything else, and the packs are written again, so a pass
    // never measures a fixture that is not the 200 packs the scenario is defined as.
    private bool AlreadyWritten(ImmutableArray<byte[]> manifests)
    {
        if (!Directory.Exists(Folder)
            || Directory.GetDirectories(Folder).Length != Packs
            || Directory.GetFiles(Folder).Length > 0)
        {
            return false;
        }

        for (var pack = 0; pack < Packs; pack++)
        {
            if (!Holds(pack, manifests[pack]))
            {
                return false;
            }
        }

        return true;
    }

    private bool Holds(int pack, ReadOnlySpan<byte> manifest)
    {
        var folder = Path.Combine(Folder, Number(pack));
        var path = Path.Combine(folder, PackManifest.FileName);
        var inside = Directory.Exists(folder) ? Directory.GetFileSystemEntries(folder) : [];
        return inside.Length == 1
            && string.Equals(inside[0], path, StringComparison.Ordinal)
            && File.Exists(path)
            && File.ReadAllBytes(path).AsSpan().SequenceEqual(manifest);
    }

    private void WritePacks(ImmutableArray<byte[]> manifests)
    {
        // Whatever is at the path goes, so a fixture that is not these packs cannot leave a file behind for
        // the next pass to read. The path was checked in the constructor.
        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, recursive: true);
        }

        for (var pack = 0; pack < Packs; pack++)
        {
            var folder = Path.Combine(Folder, Number(pack));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, PackManifest.FileName), manifests[pack]);
        }
    }
}
