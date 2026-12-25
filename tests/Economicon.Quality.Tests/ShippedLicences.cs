// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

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
        var brought = BroughtBy(build, out var theRuntime);
        return
        [
            .. Directory.EnumerateFiles(build, "*", SearchOption.AllDirectories)
                .Where(file => Binaries.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                .Select(file => (File: Path.GetRelativePath(build, file).Replace('\\', '/'),
                                 Missing: MissingFor(build, brought, theRuntime, Path.GetFileName(file))))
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
    private static string? MissingFor(
        string build, Dictionary<string, string?> brought, string theRuntime, string binary) =>
        brought.TryGetValue(binary, out var dependency)
            ? dependency is null ? MissingOwnLicence(build) : MissingRecord(build, dependency)
            : MissingOwnLicence(build) ?? MissingRecord(build, theRuntime);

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

    /// <summary>
    /// Every assembly and native library the build's dependency file names, against the dependency that
    /// brought it: the name of its package, or null for the build's own projects. <paramref name="theRuntime"/>
    /// comes back as the name the .NET runtime is recorded under, which is the licence of the program file.
    /// </summary>
    private static Dictionary<string, string?> BroughtBy(string build, out string theRuntime)
    {
        var deps = Directory.EnumerateFiles(build, "*.deps.json").Single();
        using var document = JsonDocument.Parse(File.ReadAllText(deps));
        var libraries = document.RootElement.GetProperty("libraries");
        var brought = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var system = SystemOf(build);
        theRuntime = "";

        foreach (var target in document.RootElement.GetProperty("targets").EnumerateObject())
        {
            foreach (var library in target.Value.EnumerateObject())
            {
                var type = TypeOf(libraries, library.Name);
                var dependency = string.Equals(type, "project", StringComparison.Ordinal)
                    ? null
                    : RecordedAs(library.Name, system);
                if (string.Equals(type, "runtimepack", StringComparison.Ordinal))
                {
                    theRuntime = dependency!;
                }

                foreach (var file in FilesOf(library.Value))
                {
                    brought[file] = dependency;
                }
            }
        }

        return brought;
    }

    private static string? TypeOf(JsonElement libraries, string library) =>
        libraries.TryGetProperty(library, out var entry) ? entry.GetProperty("type").GetString() : null;

    /// <summary>
    /// The folder a dependency's licence is recorded under: its package name, without the version the
    /// dependency file appends, without the "runtimepack" the runtime's entry is prefixed with, and without
    /// the system a per-system package is named after, because one licence covers every system's build.
    /// </summary>
    private static string RecordedAs(string library, string system)
    {
        var name = library.Split('/')[0];
        name = name.StartsWith("runtimepack.", StringComparison.Ordinal) ? name["runtimepack.".Length..] : name;
        return name.EndsWith($".{system}", StringComparison.OrdinalIgnoreCase)
            ? name[..^(system.Length + 1)]
            : name;
    }

    private static string SystemOf(string build)
    {
        using var report = JsonDocument.Parse(File.ReadAllText(Path.Combine(build, "release.json")));
        return report.RootElement.GetProperty("system").GetString()!;
    }

    private static IEnumerable<string> FilesOf(JsonElement library)
    {
        foreach (var section in new[] { "runtime", "native" })
        {
            if (!library.TryGetProperty(section, out var files))
            {
                continue;
            }

            foreach (var file in files.EnumerateObject())
            {
                yield return Path.GetFileName(file.Name.Replace('\\', '/'));
            }
        }
    }
}
