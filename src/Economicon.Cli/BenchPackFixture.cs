// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// The folder a bench load keeps a generated pack in: resolved and checked as that load's own before
/// anything under it is written or removed, and written only when what is there is not those very bytes
/// already. Shared by the loads that keep a pack on the disk (<see cref="ContentReadLoad"/>,
/// <see cref="PatchedContentLoad"/>), so the check that guards a recursive delete is written once.
/// </summary>
internal static class BenchPackFixture
{
    /// <summary>
    /// The pack held at <paramref name="folder"/>: where it is, and whether this call had to write it.
    /// </summary>
    /// <param name="folder">
    /// Where the pack goes. Writing it removes whatever is there, so it must be a folder of the load's own:
    /// under the machine's temporary folder, named with <paramref name="prefix"/>.
    /// </param>
    /// <param name="prefix">The load's own folder name, which every folder it may write under starts with.</param>
    /// <param name="files">The pack's files, each at its path under the folder.</param>
    /// <exception cref="ArgumentException">The folder is not one of the load's own.</exception>
    public static (string Folder, bool Wrote) Written(
        string folder, string prefix, ImmutableArray<(string Path, byte[] Bytes)> files)
    {
        ArgumentNullException.ThrowIfNull(folder);

        // A recursive delete cannot be undone, so the path is checked here, before anything is written or
        // removed: the machine's temporary folder and the load's own prefix (CLAUDE.md, on deleting files).
        // Resolved first, so a path that climbs back out of that folder is refused rather than spelled past
        // the check.
        var mine = Path.Combine(Path.GetTempPath(), prefix);
        var full = Path.GetFullPath(folder);
        if (!full.StartsWith(mine, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"The load writes and removes its pack, so '{folder}' must be a folder of its own, under "
                    + $"'{mine}'.",
                nameof(folder));
        }

        var wrote = !AlreadyThere(full, files);
        if (wrote)
        {
            Write(full, files);
        }

        return (full, wrote);
    }

    // Whether the folder already holds this very pack: those files, the same bytes, and no other file beside
    // them. Reading a few megabytes that are already there is milliseconds and happens in the scenario's
    // start, which is not timed; anything else, and the pack is written again, so a pass never measures a
    // fixture that is not the pack the scenario is defined as.
    private static bool AlreadyThere(string folder, ImmutableArray<(string Path, byte[] Bytes)> files)
    {
        if (!Directory.Exists(folder)
            || Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length != files.Length)
        {
            return false;
        }

        foreach (var (path, bytes) in files)
        {
            var full = Path.Combine(folder, path);
            if (!File.Exists(full) || !File.ReadAllBytes(full).AsSpan().SequenceEqual(bytes))
            {
                return false;
            }
        }

        return true;
    }

    private static void Write(string folder, ImmutableArray<(string Path, byte[] Bytes)> files)
    {
        // Whatever is at the path goes, so a fixture that is not this pack cannot leave a file behind for the
        // next pass to read. The path was checked above.
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        foreach (var (path, bytes) in files)
        {
            var full = Path.Combine(folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
        }
    }
}
