// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The mods a player installed beside a game's program: the packs found in the <c>mods</c> folder there and
/// every entry of that folder that is no pack, each with the reason. A game reads this once, where it builds
/// its load order, and hands what it found to the engine beside its own packs, so a mod reaches the game
/// through the one path the game's own content goes through (design principle 3).
/// </summary>
/// <remarks>
/// <para>
/// The shape is the one a player can see without being told: a folder for each mod, holding either the
/// manifest itself - a mod that is one pack - or a folder for each of the mod's packs, which is what a mod
/// carrying both a simulation half and screens of its own is. Nothing is searched below that: a pack's own
/// folders are its content.
/// </para>
/// <para>
/// A mod is read here before the game loads anything, so one that cannot be read at all is left out with the
/// fault that says why instead of stopping the game from starting. What this covers is reading - the folder
/// and the manifest. A mod that reads but does not fit the load, or whose defs are wrong, is still the load's
/// to refuse, with the pack, file and line (design section 7).
/// </para>
/// </remarks>
public sealed class InstalledMods
{
    /// <summary>What the folder a player installs mods into is called, beside the game's program.</summary>
    public const string FolderName = "mods";

    private InstalledMods(ImmutableArray<InstalledPack> packs, ImmutableArray<ContentError> refused)
    {
        Packs = packs;
        Refused = refused;
    }

    /// <summary>
    /// The packs installed, by the path each sits at under the mods folder, compared ordinally: a list two
    /// machines with the same mods installed read in the same order, whatever order their file systems hand
    /// the folders back in. Which order they <i>load</i> in is <see cref="PackOrder"/>'s to say - every pack
    /// after the packs it depends on, ties broken by pack ID - and no game's and no folder's.
    /// </summary>
    public ImmutableArray<InstalledPack> Packs { get; }

    /// <summary>
    /// Every entry of the mods folder that is no pack the engine could read, each naming the entry it is
    /// about: a folder with no manifest anywhere in it, an archive nobody unpacked, or a manifest that
    /// cannot be read. Empty for a build nobody has installed a mod into.
    /// </summary>
    public ImmutableArray<ContentError> Refused { get; }

    /// <summary>
    /// Reads the <c>mods</c> folder beside <paramref name="programFolder"/>. A program with no such folder
    /// has no mods and refuses nothing, which is every build as it is downloaded.
    /// </summary>
    /// <param name="programFolder">The folder the game's program is in.</param>
    /// <exception cref="ArgumentNullException"><paramref name="programFolder"/> is null.</exception>
    public static InstalledMods Beside(string programFolder)
    {
        ArgumentNullException.ThrowIfNull(programFolder);

        var folder = Path.Combine(programFolder, FolderName);
        if (!Directory.Exists(folder))
        {
            return new InstalledMods([], []);
        }

        var packs = ImmutableArray.CreateBuilder<InstalledPack>();
        var refused = ImmutableArray.CreateBuilder<ContentError>();
        foreach (var mod in Sorted(Directory.GetFileSystemEntries(folder)))
        {
            Read(Path.GetFileName(mod), mod, packs, refused);
        }

        return new InstalledMods(packs.ToImmutable(), refused.ToImmutable());
    }

    // What one entry of the mods folder is: the mod's own pack, the packs of a mod that has several, or
    // nothing the engine can read, which is named rather than passed over.
    private static void Read(
        string name,
        string mod,
        ImmutableArray<InstalledPack>.Builder packs,
        ImmutableArray<ContentError>.Builder refused)
    {
        if (!Directory.Exists(mod))
        {
            refused.Add(NoPack(name, "a mod is a folder, and this is a file"));
            return;
        }

        if (File.Exists(Path.Combine(mod, PackManifest.FileName)))
        {
            Accept(name, mod, packs, refused);
            return;
        }

        var parts = Sorted(Directory.GetDirectories(mod))
            .Where(part => File.Exists(Path.Combine(part, PackManifest.FileName)))
            .ToList();

        if (parts.Count == 0)
        {
            refused.Add(NoPack(
                name,
                $"this folder holds no '{PackManifest.FileName}', and neither does any folder in it"));
            return;
        }

        foreach (var part in parts)
        {
            Accept($"{name}/{Path.GetFileName(part)}", part, packs, refused);
        }
    }

    // One pack folder read the way the engine reads every pack: the folder opened and its manifest read, so
    // that a mod the load could not have taken is left out here with the engine's own fault about it. The
    // pack is opened again by the load itself, which is reading a small folder twice at start-up and nothing
    // on any later path.
    private static void Accept(
        string name,
        string folder,
        ImmutableArray<InstalledPack>.Builder packs,
        ImmutableArray<ContentError>.Builder refused)
    {
        var (pack, openFault) = FolderPack.Open(name, folder);
        if (openFault is not null)
        {
            refused.Add(openFault);
            return;
        }

        using var opened = pack!;
        var (manifest, manifestFault) = PackManifest.ReadFrom(opened);
        if (manifestFault is not null)
        {
            refused.Add(manifestFault);
            return;
        }

        packs.Add(new InstalledPack(folder, manifest!.Id));
    }

    private static ContentError NoPack(string name, string why) =>
        new(
            ContentErrorKind.PackNotFound,
            ContentStage.Reading,
            new ContentLocation(name, string.Empty, 0, 0),
            $"'{name}' in the {FolderName} folder is not a mod this game can load: {why}. A mod is a folder "
                + $"holding a '{PackManifest.FileName}', or a folder of such folders.")
        {
            Ids = [name],
        };

    // Ordinal by the entry's own name: a file system's own order differs between machines and between one
    // folder and the next, and what is read out of this - the packs a game names, the faults it prints -
    // must read the same everywhere.
    private static IEnumerable<string> Sorted(string[] entries) =>
        entries.OrderBy(Path.GetFileName, StringComparer.Ordinal);
}
