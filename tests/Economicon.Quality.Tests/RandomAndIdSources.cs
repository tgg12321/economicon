// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The sources of everything a world's results are made of: the random stream and the seed it is keyed by,
/// the namespaced ID whose 64-bit key enters every draw, the entity ID and the allocator that hands them out.
/// </summary>
internal static class RandomAndIdSources
{
    private static readonly string[] Declarations =
    [
        "struct RandomSource",
        "struct WorldSeed",
        "struct NamespacedId",
        "struct EntityId",
        "class EntityIdAllocator",
    ];

    public static IReadOnlyList<string> Paths { get; } = EngineSources.Declaring("Economicon.Core", Declarations);

    /// <summary>
    /// Every line of these sources that names a number the engine cannot repeat - floating point, which a
    /// CPU, a compiler or a JIT may round its own way, or <c>System.Random</c> - as
    /// <c>file:line: the code</c>.
    /// </summary>
    public static IReadOnlyList<string> NumbersTheEngineCannotRepeat() =>
        [.. Paths.SelectMany(Uses).Order(StringComparer.Ordinal)];

    private static IEnumerable<string> Uses(string path)
    {
        var source = EngineSources.Text(path);

        return FloatingPointUse.In(path, source)
            .Select(use => use.ToString())
            .Concat(SystemRandomUse.In(path, source).Select(use => use.ToString()));
    }
}
