// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a packed build's own dependency file says about the files it ships: which dependency brought each
/// one, and which of them the publish wrote itself out of this repository's projects. It is the build's own
/// account of itself, written by the publish, so a file the step handled differently from what it declared
/// shows up against it.
/// </summary>
internal sealed class ShippedDependencies
{
    /// <summary>Against each file the dependency file names, the package that brought it, or null for one
    /// of this repository's own projects.</summary>
    private readonly Dictionary<string, string?> _brought;

    private ShippedDependencies(Dictionary<string, string?> brought, string theRuntime)
    {
        _brought = brought;
        TheRuntime = theRuntime;
    }

    /// <summary>The name the .NET runtime is recorded under, which is the licence of the program file.</summary>
    internal string TheRuntime { get; }

    /// <summary>Read from the one dependency file a packed build carries.</summary>
    internal static ShippedDependencies Of(string build)
    {
        var deps = Directory.EnumerateFiles(build, "*.deps.json").Single();
        using var document = JsonDocument.Parse(File.ReadAllText(deps));
        var libraries = document.RootElement.GetProperty("libraries");
        var brought = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var system = SystemOf(build);
        var theRuntime = "";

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

        return new ShippedDependencies(brought, theRuntime);
    }

    /// <summary>
    /// Whether the dependency file names <paramref name="file"/> at all, by its name alone, and if it does,
    /// which dependency brought it: null for one of this repository's own projects. What it does not name is
    /// the program a player starts and everything the packing step wrote beside the build.
    /// </summary>
    internal bool TryWhatBrought(string file, out string? dependency) =>
        _brought.TryGetValue(file, out dependency);

    /// <summary>
    /// Whether a package brought <paramref name="file"/>, by its name alone. The publish copies such a file
    /// byte for byte out of the package cache, so its contents are the same on every machine that packs.
    /// </summary>
    internal bool APackageBrought(string file) =>
        TryWhatBrought(file, out var dependency) && dependency is not null;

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
