// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Quality.Tests;

/// <summary>
/// The sources of <c>NamespacedId</c>: every file in Mercator.Core that declares it.
/// </summary>
internal static class NamespacedIdSources
{
    private static readonly string[] Declarations = ["struct NamespacedId"];

    public static IReadOnlyList<string> Paths { get; } = EngineSources.Declaring("Mercator.Core", Declarations);

    public static IReadOnlyList<CultureSensitiveTextUse> CultureSensitiveTextUses() =>
        [.. Paths.SelectMany(path => CultureSensitiveTextUse.In(path, EngineSources.Text(path)))];
}
