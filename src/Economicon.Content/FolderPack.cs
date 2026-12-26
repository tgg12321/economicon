// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// A pack held as a folder of files. The same pack as a zip archive (<see cref="ZipPack"/>) gives the same
/// list and the same bytes.
/// </summary>
public sealed class FolderPack : ContentPack
{
    private readonly string _root;

    private FolderPack(string pack, string root, ImmutableArray<string> files, ContentLimits limits)
        : base(pack, files, limits) => _root = root;

    /// <summary>Opens the folder at <paramref name="root"/> as the pack with ID <paramref name="pack"/>.</summary>
    /// <param name="pack">The ID every value and every fault from this pack is named under.</param>
    /// <param name="root">The folder the pack's paths are relative to.</param>
    /// <param name="limits">What the pack may not exceed, or <see langword="null"/> for the usual limits.</param>
    public static PackOpenResult Open(string pack, string root, ContentLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(root);

        if (!Directory.Exists(root))
        {
            var missing = Fault(
                pack,
                string.Empty,
                ContentErrorKind.PackNotFound,
                "there is no folder for this pack to read");
            return new PackOpenResult(null, missing with { Ids = [pack] });
        }

        return OpenTheFolderThatIsThere(pack, root, limits);
    }

    /// <summary>
    /// Opens a folder a caller has already found: the same as <see cref="Open"/> without asking the file
    /// system a second time whether the folder is there.
    /// </summary>
    // A set asks that question of every source it opens to tell a folder pack from an archive
    // (PackSet.OpenAs), and asking again costs 22 µs a pack on the owner's PC - 4.4 ms of a 200-pack load,
    // a fifth of it (work/m3-content-packs/progress.md, T13).
    internal static PackOpenResult OpenTheFolderThatIsThere(string pack, string root, ContentLimits? limits)
    {
        limits ??= new ContentLimits();
        var found = new List<Entry>();
        Gather(new DirectoryInfo(root), string.Empty, found);

        // Sorted before anything is judged, so the fault a broken pack reports is the same one on every
        // machine however the file system handed its entries over.
        found.Sort(static (one, other) => StringComparer.Ordinal.Compare(one.Path, other.Path));
        var files = ImmutableArray.CreateBuilder<string>(found.Count);
        var byFoldedPath = new Dictionary<string, string>(found.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in found)
        {
            if (Refusal(pack, entry, byFoldedPath) is { } refusal)
            {
                return new PackOpenResult(null, refusal);
            }

            byFoldedPath.Add(entry.Path, entry.Path);
            files.Add(entry.Path);
        }

        return new PackOpenResult(new FolderPack(pack, root, files.DrainToImmutable(), limits), null);
    }

    /// <inheritdoc/>
    protected override PackFileResult ReadWithinTheLimits(string path)
    {
        using var file = new FileStream(FullPathOf(path), FileMode.Open, FileAccess.Read, FileShare.Read);

        // The length the file system reports only sizes the buffer; the limit is enforced on the bytes that
        // actually arrive, so a size reported wrongly can never get a byte past it (design section 8).
        var length = file.Length;
        var capacity = length > 0 && length <= Limits.MaxFileBytes ? (int)length : 0;
        return CopyWithinTheLimits(path, file, capacity, static _ => null);
    }

    /// <inheritdoc/>
    protected override PackFileOpen OpenWithinTheLimits(string path) =>
        new(new FileStream(FullPathOf(path), FileMode.Open, FileAccess.Read, FileShare.Read), null);

    private static ContentError? Refusal(string pack, Entry entry, Dictionary<string, string> byFoldedPath)
    {
        if (entry.IsLink)
        {
            // A zip pack cannot carry a link at all, and the folder and zip forms of one pack must give the
            // same files and the same bytes. A link out of the pack would also read what the pack does not
            // own, and one into it would list a file the pack already holds a second time.
            return Fault(
                pack,
                entry.Path,
                ContentErrorKind.PackHoldsLink,
                "a pack cannot hold a symbolic link or a junction; put the file itself here");
        }

        if (PackPath.Fault(entry.Path) is { } fault)
        {
            return Fault(pack, entry.Path, ContentErrorKind.PathNotInsidePack, fault);
        }

        return PathClash(pack, entry.Path, byFoldedPath);
    }

    private static void Gather(DirectoryInfo folder, string prefix, List<Entry> found)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            var path = prefix + entry.Name;

            // A link is never followed and never listed, so no walk can leave the pack or go round a loop.
            // Asking an entry for its link target opens the file again on Windows - 5.7 ms of a 200-pack
            // load, a quarter of it (work/m3-content-packs/progress.md, T13) - and only an entry the
            // enumeration already marked a reparse point can have one. A reparse point that is not a link
            // (a cloud-storage placeholder) still has no link target and is an ordinary file, which is why
            // the target is what decides and the attribute only says whether to ask.
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint) && entry.LinkTarget is not null)
            {
                found.Add(new Entry(path, IsLink: true));
            }
            else if (entry is DirectoryInfo child)
            {
                // A folder whose own name no pack may hold stops the walk there: everything under it would
                // carry the same broken name.
                if (PackPath.Fault(path) is null)
                {
                    Gather(child, path + "/", found);
                }
                else
                {
                    found.Add(new Entry(path, IsLink: false));
                }
            }
            else
            {
                found.Add(new Entry(path, IsLink: false));
            }
        }
    }

    private string FullPathOf(string path) =>
        Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar));

    private readonly record struct Entry(string Path, bool IsLink);
}
