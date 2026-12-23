// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The restore settings a modder's folder is given here: the two feed folders and nothing else. No package
/// comes off the network, the package folder is that folder's own, and the machine's package cache is out of
/// the way both as a folder to install into and as a fallback to read from - a fallback NuGet reads before
/// any source, so a pack of the same version left there by an earlier run would shadow the feed in silence.
/// </summary>
internal static class ModRestoreSettings
{
    /// <summary>The file NuGet reads them from, written at the root of the modder's folder.</summary>
    public const string FileName = "NuGet.config";

    /// <summary>The settings that restore the engine from <paramref name="feed"/> and from nowhere else.</summary>
    public static string OnlyFrom(PackedFeed feed) =>
        $"""
        <?xml version="1.0" encoding="utf-8"?>
        <configuration>
          <config>
            <add key="globalPackagesFolder" value="packages" />
          </config>
          <packageSources>
            <clear />
            <add key="engine" value="{feed.Folder}" />
            <add key="engine-dependencies" value="{feed.DependencyFolder}" />
          </packageSources>
          <fallbackPackageFolders>
            <clear />
          </fallbackPackageFolders>
        </configuration>
        """;
}
