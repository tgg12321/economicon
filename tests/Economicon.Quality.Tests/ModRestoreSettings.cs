// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The restore settings a mod's folder is given in a test: the packed feed and nothing else. No package comes
/// off the network, the package folder is that folder's own, and the machine's package cache is out of the way
/// both as a folder to install into and as a fallback to read from - a fallback NuGet reads before any source,
/// so a pack of the same version left there by an earlier run would shadow the feed in silence.
/// </summary>
internal static class ModRestoreSettings
{
    /// <summary>The file NuGet reads them from, written at the root of the modder's folder.</summary>
    public const string FileName = "NuGet.config";

    /// <summary>Both feed folders, for a folder whose projects install the engine's packages themselves.</summary>
    public static string OnlyFrom(PackedFeed feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        return Config(
            $"""
                 <clear />
                 <add key="engine" value="{feed.Folder}" />
                 <add key="engine-dependencies" value="{feed.DependencyFolder}" />
             """);
    }

    /// <summary>
    /// The dependency feed only, for a folder whose own files name the engine's feed: the guide's steps write a
    /// <c>NuGet.config</c> of their own, and NuGet merges that one over this. The engine's dependencies are not
    /// in it because a modder gets those from the public source, which a test has no network for.
    /// </summary>
    public static string FromTheDependencyFeedAlone(PackedFeed feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        return Config(
            $"""
                 <clear />
                 <add key="engine-dependencies" value="{feed.DependencyFolder}" />
             """);
    }

    private static string Config(string packageSources) =>
        $"""
        <?xml version="1.0" encoding="utf-8"?>
        <configuration>
          <config>
            <add key="globalPackagesFolder" value="packages" />
          </config>
          <packageSources>
        {packageSources}
          </packageSources>
          <fallbackPackageFolders>
            <clear />
          </fallbackPackageFolders>
        </configuration>
        """;
}
