// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The load <c>engine:content-read</c> measures: one folder pack of 20,000 defs of four types, 10 fields and
/// 2 references each, read, bound and validated on one thread through the calls a game makes to load its
/// content (<see cref="PackSet.Open"/> and <see cref="ContentLoad.Of"/>). The pack lives in one folder of the
/// machine, written the first time and read by every pass after that, so a pass reads content that has been
/// on the disk as a player's has; a pass that had to write it says so (<see cref="Produced"/>). Writing and
/// checking happen in the scenario's start, which is not timed, as <see cref="PackOrderLoad"/> does it.
/// Public so the tests and the suite can run it, as that load is.
/// </summary>
public sealed class ContentReadLoad
{
    /// <summary>How many defs a tick reads, binds and validates (goal.md, *Performance*).</summary>
    public const int Defs = 20_000;

    /// <summary>How many def types those defs are spread over, one def file each.</summary>
    public const int DefTypes = 4;

    /// <summary>How many defs each type's file holds.</summary>
    public const int DefsPerType = Defs / DefTypes;

    /// <summary>How many fields each def writes, its type and its ID apart.</summary>
    public const int FieldsPerDef = 10;

    /// <summary>How many of those fields are references to other defs.</summary>
    public const int ReferencesPerDef = 2;

    // Named after what writes it, so a folder found on a machine says where it came from, and the same name
    // on every run: one open of a file this machine wrote a second ago costs several times one of a file that
    // has been on the disk (PackOrderLoad; work/m3-content-packs/progress.md, T13). A test's folder carries
    // the same prefix, which is what the load will delete under (CLAUDE.md, on deleting files).
    private const string FolderPrefix = "economicon-bench-content-read";

    private readonly DefTypeRegistry _defTypes;

    /// <summary>The machine's one bench fixture: the pack every pass of the scenario reads.</summary>
    public ContentReadLoad()
        : this(Path.Combine(Path.GetTempPath(), FolderPrefix))
    {
    }

    /// <summary>
    /// The same pack in <paramref name="folder"/>, for a test that must not write over the fixture a
    /// measurement on this machine reads.
    /// </summary>
    /// <param name="folder">
    /// Where the pack is. Writing it removes whatever is there, so it must be a folder of this load's own:
    /// under the machine's temporary folder, named with the fixture's prefix.
    /// </param>
    public ContentReadLoad(string folder)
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
                $"The load writes and removes its pack, so '{folder}' must be a folder of its own, under "
                    + $"'{mine}'.",
                nameof(folder));
        }

        Folder = full;
        var files = ContentReadPack.Files();
        WrotePack = !AlreadyWritten(files);
        if (WrotePack)
        {
            WritePack(files);
        }

        Sources = [Folder];

        // The def types are registered once, in the start, as the other loads build their world there: a
        // tick measures reading and binding and not the registration a game does once at launch.
        _defTypes = DefTypeRegistry();
    }

    /// <summary>The folder the pack is read from: the pack's own folder, its manifest at the top of it.</summary>
    public string Folder { get; }

    /// <summary>Where the pack is, as the loading call takes it.</summary>
    public ImmutableArray<string> Sources { get; }

    /// <summary>
    /// Whether this load had to write the pack rather than read the one already there. A pass that wrote it
    /// read files written seconds earlier, which on a PC with a virus scanner in the path costs several
    /// times as much per open, so its time is not the load's (work/m3-content-packs/progress.md, T13).
    /// </summary>
    public bool WrotePack { get; }

    /// <summary>
    /// How many defs the ticks run so far bound; none until one has run. A tick binds all 20,000 or throws,
    /// so the count says which ticks really ran: nothing in the loop can be dropped while it is read after
    /// the pass.
    /// </summary>
    public long DefsBound { get; private set; }

    /// <summary>
    /// What the pass produced, as its report line says it: the defs its ticks bound, and whether this pass
    /// had to write the pack first.
    /// </summary>
    public string Produced => FormattableString.Invariant(
        $"{DefsBound} defs bound{(WrotePack ? ", pack written by this pass" : string.Empty)}");

    /// <summary>
    /// The scenario's four def types, registered through the one public call the engine's own def types, a
    /// sample pack's and a mod's all go through (design principle 3).
    /// </summary>
    public static DefTypeRegistry DefTypeRegistry()
    {
        var registry = new DefTypeRegistry();
        registry.Add<ContentReadThing>(ContentReadPack.TypeId(0), ContentReadDefs.Default);
        registry.Add<ContentReadGroup>(ContentReadPack.TypeId(1), ContentReadDefs.Default);
        registry.Add<ContentReadPart>(ContentReadPack.TypeId(2), ContentReadDefs.Default);
        registry.Add<ContentReadSpan>(ContentReadPack.TypeId(3), ContentReadDefs.Default);
        return registry;
    }

    /// <summary>Reads, binds and validates the pack's 20,000 defs, as a game's own load does.</summary>
    /// <exception cref="InvalidOperationException">
    /// The pack could not be read, bound or validated. A faulted load binds nothing, so a tick measuring one
    /// would measure the fault path instead of the work (<see cref="ContentLoad.Defs"/>).
    /// </exception>
    public void RunTick()
    {
        using var packs = PackSet.Open(Sources);
        var load = ContentLoad.Of(packs, _defTypes, new RuleValueCatalogue([]));
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The benchmark's own pack under '{Folder}' did not load: {load.Errors[0]}");
        }

        DefsBound += load.Defs.Length;
    }

    private string PathOf(int file) =>
        file == 0
            ? Path.Combine(Folder, PackManifest.FileName)
            : Path.Combine(Folder, "defs", ContentReadPack.TypeIds[file - 1] + ".json");

    // Whether the folder already holds this very pack: the manifest, a folder of def files and nothing else
    // beside them, the same bytes. Reading 6 MB that is already there is milliseconds and happens in the
    // start, which is not timed; anything else, and the pack is written again, so a pass never measures a
    // fixture that is not the pack the scenario is defined as.
    private bool AlreadyWritten(ImmutableArray<byte[]> files)
    {
        var defs = Path.Combine(Folder, "defs");
        if (!Directory.Exists(Folder)
            || Directory.GetFiles(Folder).Length != 1
            || Directory.GetDirectories(Folder).Length != 1
            || !Directory.Exists(defs)
            || Directory.GetFileSystemEntries(defs).Length != DefTypes)
        {
            return false;
        }

        for (var file = 0; file < files.Length; file++)
        {
            var path = PathOf(file);
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(files[file]))
            {
                return false;
            }
        }

        return true;
    }

    private void WritePack(ImmutableArray<byte[]> files)
    {
        // Whatever is at the path goes, so a fixture that is not this pack cannot leave a file behind for the
        // next pass to read. The path was checked in the constructor.
        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, recursive: true);
        }

        Directory.CreateDirectory(Path.Combine(Folder, "defs"));
        for (var file = 0; file < files.Length; file++)
        {
            File.WriteAllBytes(PathOf(file), files[file]);
        }
    }

}
