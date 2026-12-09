// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// A pack held as a folder of files: the list of files it holds, and the bytes of one of them. The list is
/// relative to the pack root with forward slashes and in ordinal order, so Windows, Linux and macOS see the
/// same pack (design section 7). Nothing outside the folder is ever read (design section 8).
/// </summary>
public sealed class FolderPack
{
    // Reading a file in one piece would mean trusting the length it reports before a byte of it has arrived.
    private const int ChunkBytes = 64 * 1024;

    private readonly string _root;

    private FolderPack(string pack, string root, ImmutableArray<string> files)
    {
        Pack = pack;
        _root = root;
        Files = files;
    }

    /// <summary>The ID of this pack, named in every value and every fault that comes from it.</summary>
    public string Pack { get; }

    /// <summary>
    /// Every file the pack holds, relative to the pack root with forward slashes, in ordinal order.
    /// </summary>
    public ImmutableArray<string> Files { get; }

    /// <summary>Opens the folder at <paramref name="root"/> as the pack with ID <paramref name="pack"/>.</summary>
    public static PackOpenResult Open(string pack, string root)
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

        return new PackOpenResult(new FolderPack(pack, root, files.DrainToImmutable()), null);
    }

    /// <summary>Reads one file of the pack by its path in <see cref="Files"/>.</summary>
    public PackFileResult Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (PackPath.Fault(path) is { } fault)
        {
            return new PackFileResult(default, Fault(Pack, path, ContentErrorKind.PathNotInsidePack, fault));
        }

        if (ImmutableArray.BinarySearch(Files, path, StringComparer.Ordinal) < 0)
        {
            return new PackFileResult(
                default,
                Fault(Pack, path, ContentErrorKind.FileNotInPack, "this pack has no file at that path"));
        }

        return ReadWithinTheLimit(path);
    }

    private PackFileResult ReadWithinTheLimit(string path)
    {
        using var file = new FileStream(FullPathOf(path), FileMode.Open, FileAccess.Read, FileShare.Read);

        // The length the file system reports only sizes the buffer; the limit is enforced on the bytes that
        // actually arrive, so a size reported wrongly can never get a byte past it (design section 8).
        var length = file.Length;
        var buffered = new MemoryStream((int)(length > 0 && length <= ContentLimits.MaxFileBytes ? length : 0));
        var chunk = new byte[ChunkBytes];
        var total = 0L;
        int read;
        while ((read = file.Read(chunk, 0, chunk.Length)) > 0)
        {
            total += read;
            if (total > ContentLimits.MaxFileBytes)
            {
                return new PackFileResult(
                    default,
                    Fault(
                        Pack,
                        path,
                        ContentErrorKind.FileTooLarge,
                        $"a file of a pack cannot hold more than {ContentLimits.MaxFileBytes} bytes"));
            }

            buffered.Write(chunk, 0, read);
        }

        // The buffer itself rather than a copy of it: the bytes go straight to the reader, which keeps them.
        return new PackFileResult(buffered.GetBuffer().AsMemory(0, (int)total), null);
    }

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

        if (!byFoldedPath.TryGetValue(entry.Path, out var first))
        {
            return null;
        }

        // The pack is listed in ordinal order, so the path the error leads with is the same one on every
        // machine whichever of the two the file system handed over first.
        var clash = Fault(
            pack,
            first,
            ContentErrorKind.PathsDifferOnlyInCase,
            "two files of this pack have paths that differ only in case, so which file a path means would "
            + "depend on the machine");
        return clash with { Also = new ContentLocation(pack, entry.Path, 0, 0) };
    }

    private static void Gather(DirectoryInfo folder, string prefix, List<Entry> found)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            var path = prefix + entry.Name;

            // A link is never followed and never listed, so no walk can leave the pack or go round a loop.
            if (entry.LinkTarget is not null)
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

    private static ContentError Fault(string pack, string path, ContentErrorKind kind, string message) =>
        new(kind, ContentStage.Reading, new ContentLocation(pack, path, 0, 0), message);

    private string FullPathOf(string path) =>
        Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar));

    private readonly record struct Entry(string Path, bool IsLink);
}
