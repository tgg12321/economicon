// SPDX-License-Identifier: AGPL-3.0-only

using System.Xml.Linq;

namespace Economicon.Quality.Tests;

/// <summary>
/// The one file that says what the engine ships and at what version: the repo's root Directory.Build.props.
/// No project declares a package id or a version of its own, so renaming the engine is renaming its projects
/// and nothing else (work/m6-mod-sdk/goal.md, *Done when*).
/// </summary>
internal static class ShippedPackageSettings
{
    /// <summary>The settings file, as a path from the checkout.</summary>
    public const string FileName = "Directory.Build.props";

    /// <summary>The property every produced package takes its version from.</summary>
    public const string VersionProperty = "EconomiconPackageVersion";

    /// <summary>The version the settings file declares.</summary>
    public static string Version => PropertyValue(VersionProperty);

    private static string PropertyValue(string property) =>
        XDocument
            .Load(Path.Combine(Worktree.Root, FileName))
            .Descendants()
            .SingleOrDefault(element => string.Equals(element.Name.LocalName, property, StringComparison.Ordinal))
            ?.Value
        ?? throw new InvalidOperationException($"{FileName} declares no {property}.");
}
