// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The committed sample pack that mods the sample code mod, found by the dependency its own manifest declares
/// rather than named: no test but that pack's own may name a sample data pack
/// (<see cref="SamplePackNamesTests"/>), and a game finds it the same way - one folder of packs among the
/// others, with nothing of the engine's or of a test's knowing which one it is.
/// </summary>
internal static class ModOfTheSampleMod
{
    /// <summary>The ID of the code mod's pack, which the pack that mods it declares as its dependency.</summary>
    private const string TheCodeModsPackId = "sample.code";

    /// <summary>The pack folder itself, as a path a scenario file written anywhere can name.</summary>
    public static string Pack()
    {
        var packs = Directory
            .EnumerateDirectories(Path.Combine(Worktree.Root, "samples"))
            .Select(sample => Path.Combine(sample, "pack"))
            .Where(pack => File.Exists(Path.Combine(pack, PackManifest.FileName))
                && IsDataOver(ManifestOf(pack)))
            .ToArray();

        Assert.That(packs, Has.Length.EqualTo(1), "one sample pack of files alone depends on the code mod's pack");
        return packs[0];
    }

    /// <summary>Every file that pack is committed with, by its path within the pack folder.</summary>
    public static string[] Files()
    {
        var pack = Pack();
        return [.. Directory
            .EnumerateFiles(pack, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(pack, file))
            .Order(StringComparer.Ordinal)];
    }

    // Files alone, because the code mod's own screens are a pack over it too, and that one is the same mod's
    // other half and no mod of it.
    private static bool IsDataOver(PackManifest manifest) =>
        !manifest.CarriesCode
        && manifest.Dependencies.Any(dependency =>
            string.Equals(dependency.Id, TheCodeModsPackId, StringComparison.Ordinal));

    private static PackManifest ManifestOf(string pack) =>
        PackManifest.Read(pack, File.ReadAllBytes(Path.Combine(pack, PackManifest.FileName))).Manifest!;
}
