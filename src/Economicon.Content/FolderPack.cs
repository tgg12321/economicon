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
            return new PackOpenResult(
                null,
                new ContentError(
                    ContentErrorKind.PackNotFound,
                    ContentStage.Reading,
                    new ContentLocation(pack, string.Empty, 0, 0),
                    "there is no folder for this pack to read")
                {
                    Ids = [pack],
                });
        }

        var files = new List<string>();
        Collect(new DirectoryInfo(root), string.Empty, files);
        files.Sort(StringComparer.Ordinal);
        return new PackOpenResult(new FolderPack(pack, root, [.. files]), null);
    }

    /// <summary>Reads one file of the pack by its path in <see cref="Files"/>.</summary>
    public PackFileResult Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (!Files.Contains(path, StringComparer.Ordinal))
        {
            return new PackFileResult(
                default,
                new ContentError(
                    ContentErrorKind.FileNotInPack,
                    ContentStage.Reading,
                    new ContentLocation(Pack, path, 0, 0),
                    "this pack has no file at that path"));
        }

        return new PackFileResult(File.ReadAllBytes(FullPathOf(path)), null);
    }

    private static void Collect(DirectoryInfo folder, string prefix, List<string> files)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            var path = prefix + entry.Name;
            if (entry is DirectoryInfo child)
            {
                Collect(child, path + "/", files);
            }
            else
            {
                files.Add(path);
            }
        }
    }

    private string FullPathOf(string path) =>
        Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar));
}
