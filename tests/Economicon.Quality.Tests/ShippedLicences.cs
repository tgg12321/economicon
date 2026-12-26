// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// Whether every assembly and native library a packed build ships has its licence text inside the build.
/// A player downloads the engine, the game, the .NET runtime and a handful of libraries in one folder, and
/// every one of those carries terms that say the licence must travel with the copy.
/// </summary>
/// <remarks>
/// Read from the build's own dependency file, which names every assembly and native library it ships and
/// the dependency that brought each one. That is a different source from the one the packing step collects
/// the licences by (the publish's resolved files), so a dependency the step missed shows up here.
/// </remarks>
internal static class ShippedLicences
{
    /// <summary>The folder inside the build the licences are collected into.</summary>
    internal const string Folder = "licences";

    /// <summary>The licence of the game and the engine, at the top of that folder.</summary>
    internal const string OwnLicence = "LICENSE.txt";

    /// <summary>What a self-contained build carries that a player could run or load.</summary>
    private static readonly string[] Binaries = [".dll", ".exe", ".so", ".dylib"];

    /// <summary>
    /// Every assembly and native library under <paramref name="build"/> with no licence text beside it, as
    /// "&lt;file&gt;: &lt;what is missing&gt;". Empty is a build a player may legally keep.
    /// </summary>
    internal static IReadOnlyList<string> UncoveredUnder(string build)
    {
        var dependencies = ShippedDependencies.Of(build);
        return
        [
            .. Directory.EnumerateFiles(build, "*", SearchOption.AllDirectories)
                .Where(file => Binaries.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                .Select(file => (File: Path.GetRelativePath(build, file).Replace('\\', '/'),
                                 Missing: MissingFor(build, dependencies, Path.GetFileName(file))))
                .Where(uncovered => uncovered.Missing is not null)
                .Select(uncovered => $"{uncovered.File}: {uncovered.Missing}"),
        ];
    }

    /// <summary>
    /// What the licence of <paramref name="binary"/> is missing, or null when its text is in the build. A
    /// binary the dependency file does not name at all is the program a player starts, which is the .NET
    /// apphost renamed to the game: it needs the licence of the repository's own code, whose program it
    /// became, and the .NET runtime's, whose file it is.
    /// </summary>
    private static string? MissingFor(string build, ShippedDependencies dependencies, string binary) =>
        dependencies.TryWhatBrought(binary, out var dependency)
            ? dependency is null ? MissingOwnLicence(build) : MissingRecord(build, dependency)
            : MissingOwnLicence(build) ?? MissingRecord(build, dependencies.TheRuntime);

    private static string? MissingOwnLicence(string build) =>
        Holds(Path.Combine(build, Folder, OwnLicence))
            ? null
            : $"the build ships no {Folder}/{OwnLicence}, which is the licence of its own code";

    private static string? MissingRecord(string build, string dependency)
    {
        var folder = Path.Combine(build, Folder, dependency);
        return Directory.Exists(folder) && Directory.EnumerateFiles(folder).Any(Holds)
            ? null
            : $"{dependency} brought it, and the build holds no licence text in {Folder}/{dependency}";
    }

    private static bool Holds(string file) => File.Exists(file) && new FileInfo(file).Length > 0;
}
