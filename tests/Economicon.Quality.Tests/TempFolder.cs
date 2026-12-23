// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The OS temp folder by its real path. macOS answers <c>/var/...</c> where <c>/var</c> is a link to
/// <c>/private/var</c>, and a build given the first spelling mixes the two: a restore installs one package twice at
/// once and fails on the second, and a pack leaves in its assemblies the paths it was meant to map away.
/// </summary>
internal static class TempFolder
{
    public static string Path { get; } = WithoutLinks(System.IO.Path.GetTempPath());

    /// <summary>The same folder with every link on the way to it followed.</summary>
    public static string WithoutLinks(string folder)
    {
        var full = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(folder));
        if (System.IO.Path.GetDirectoryName(full) is not { } parent)
        {
            return full;
        }

        var here = System.IO.Path.Combine(WithoutLinks(parent), System.IO.Path.GetFileName(full));
        return new DirectoryInfo(here).ResolveLinkTarget(returnFinalTarget: true) is { } target
            ? WithoutLinks(target.FullName)
            : here;
    }
}
