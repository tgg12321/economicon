// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Audio.Tests;

/// <summary>
/// The packs a test plays sound out of: a scratch folder it writes its own into, and the engine's own audio
/// pack where a game puts it in its load order. Every pack is read off disk exactly as a mod's is, so the
/// buses the engine ships are the ones these tests load (work/engine-audio/progress.md, T3).
/// </summary>
internal sealed class AudioPacks : IDisposable
{
    /// <summary>The engine's own audio pack, copied beside the tests by the test project.</summary>
    public static string TheEnginesOwn => Path.Combine(AppContext.BaseDirectory, "packs", "economicon.audio");

    private readonly string _folder = Directory.CreateTempSubdirectory("economicon-audio-packs-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// Writes one pack: its manifest, the one defs file it holds and whatever files it ships. Every pack but
    /// <c>base</c> depends on <c>base</c>, so a test that writes two gets them in the order it names them.
    /// </summary>
    public void Write(string pack, string? defs, params (string Path, byte[] Bytes)[] files)
    {
        var root = Path.Combine(_folder, pack);
        var dependencies = string.Equals(pack, "base", StringComparison.Ordinal)
            ? string.Empty
            : ""","dependencies":["base"]""";
        Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, PackManifest.FileName),
            $$"""{"id":"{{pack}}","version":"1.0.0","gameVersions":"(,)"{{dependencies}}}""");
        if (defs is not null)
        {
            Directory.CreateDirectory(Path.Combine(root, "defs"));
            File.WriteAllText(Path.Combine(root, "defs", "audio.json"), defs);
        }

        foreach (var (path, bytes) in files)
        {
            var file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }
    }

    /// <summary>The packs written here, in the load order named.</summary>
    public PackSet Open(params string[] packsInLoadOrder) =>
        PackSet.Open([.. packsInLoadOrder.Select(pack => Path.Combine(_folder, pack))]);

    /// <summary>The same, with the engine's own audio pack in the order as a game ships it.</summary>
    public PackSet OpenBesideTheEnginesOwn(params string[] packsInLoadOrder) =>
        PackSet.Open([TheEnginesOwn, .. packsInLoadOrder.Select(pack => Path.Combine(_folder, pack))]);
}
