// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Quality.Tests;

/// <summary>
/// The mods the idle game ships as samples, as a job installs them beside a built game: the one that is files
/// alone and the one that carries code, each found on disk rather than named here. A sample pack that brings
/// no def types of its own is a modder's pack as far as everything else is concerned, so no test but its own
/// may name it (<see cref="SamplePackNamesTests"/>) - which is why the folder and the pack IDs below are read
/// out of <c>samples/</c> and not written down.
/// </summary>
internal static class InstalledSampleMods
{
    /// <summary>
    /// The pack the idle game's content is, which the mod of files alone names as what it needs. Reading the
    /// mod's dependency is what tells it from the other sample data mods, which depend on other games' packs.
    /// </summary>
    private const string TheGamesOwnPack = "idle";

    private const string PackManifestName = "pack.json";

    /// <summary>The folder the idle game's mod of files alone is committed in, as a job installs it.</summary>
    public static string DataModFolder => TheDataModOfTheIdleGame();

    /// <summary>
    /// The ID of every pack the two mods bring, in ordinal order: a run started with them installed beside it
    /// has to report having loaded each one.
    /// </summary>
    public static string[] PacksOfBothMods =>
    [
        .. PackIdsUnder(DataModFolder)
            .Concat(PackIdsUnder(IdleGameCodeModLayout.ScreensFolder))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>
    /// The sample folder holding no project of its own whose packs name the idle game's content as what they
    /// need: a mod of files alone, of this game and not another sample's.
    /// </summary>
    private static string TheDataModOfTheIdleGame()
    {
        var found = Directory
            .EnumerateDirectories(Path.Combine(Worktree.Root, "samples"))
            .Where(folder => !Directory.EnumerateFiles(folder, "*.csproj").Any())
            .Where(folder => ManifestsUnder(folder).Any(NeedsTheGamesOwnPack))
            .Select(Path.GetFileName)
            .ToArray();

        return found.SingleOrDefault()
            ?? throw new InvalidOperationException(
                $"Expected one sample data mod of the idle game under samples/, found {found.Length}.");
    }

    private static bool NeedsTheGamesOwnPack(string manifest) =>
        Read(
            manifest,
            declared => declared
                .GetProperty("dependencies")
                .EnumerateArray()
                .Any(needed => string.Equals(needed.GetString(), TheGamesOwnPack, StringComparison.Ordinal)));

    /// <summary>The ID each pack of a sample folder declares, one folder down, as the packs are laid out.</summary>
    private static IEnumerable<string> PackIdsUnder(string folder) =>
        ManifestsUnder(Path.Combine(Worktree.Root, "samples", folder))
            .Select(manifest => Read(manifest, declared => declared.GetProperty("id").GetString()!));

    private static IEnumerable<string> ManifestsUnder(string folder) =>
        Directory
            .EnumerateDirectories(folder)
            .Select(pack => Path.Combine(pack, PackManifestName))
            .Where(File.Exists);

    /// <summary>
    /// What a pack's manifest declares, read with the same JSON reader the engine's own uses: a manifest may
    /// hold comments, and these do. Read through a function so the document is closed again either way.
    /// </summary>
    private static T Read<T>(string manifest, Func<JsonElement, T> of)
    {
        using var declared = JsonDocument.Parse(
            File.ReadAllText(manifest),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        return of(declared.RootElement);
    }
}
