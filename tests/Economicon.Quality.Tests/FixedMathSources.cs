// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The sources of <c>Fixed64</c>, <c>DMath</c> and the money helpers: every file in Economicon.Core that
/// declares one of the two types.
/// </summary>
internal static class FixedMathSources
{
    private static readonly string[] Declarations = ["partial struct Fixed64", "partial class DMath"];

    public static IReadOnlyList<string> Paths { get; } = EngineSources.Declaring("Economicon.Core", Declarations);

    public static IReadOnlyList<FloatingPointUse> FloatingPointUses() =>
        [.. Paths.SelectMany(path => FloatingPointUse.In(path, EngineSources.Text(path)))];
}
