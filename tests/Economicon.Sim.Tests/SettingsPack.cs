// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;

namespace Economicon.Sim.Tests;

/// <summary>
/// A pack written for one test, holding nothing but world-settings defs: what a game's base pack gives the
/// engine its own numbers through, in the shapes the sample pack cannot hold at once - a number no world can
/// have, and two defs where a world can run on only one.
/// </summary>
internal sealed class SettingsPack : IDisposable
{
    private const string PackId = "settings";

    /// <summary>The names the defs are written under, in the order the test asks for them.</summary>
    private static readonly string[] Names = ["one", "two"];

    private readonly DirectoryInfo _folder;

    private SettingsPack(DirectoryInfo folder) => _folder = folder;

    /// <summary>A pack holding one world-settings def per chunk size named, and nothing else.</summary>
    internal static SettingsPack Writing(params int[] chunkSizes)
    {
        var folder = Directory.CreateTempSubdirectory("econ-settings-pack");
        File.WriteAllText(
            Path.Combine(folder.FullName, PackManifest.FileName),
            $$"""{ "id": "{{PackId}}", "version": "1.0.0", "gameVersions": "(,)" }""");
        Directory.CreateDirectory(Path.Combine(folder.FullName, "defs"));
        var defs = chunkSizes.Select((size, which) => Def(Names[which], size));
        File.WriteAllText(
            Path.Combine(folder.FullName, "defs", "world.json"),
            "[" + string.Join(",", defs) + "]");
        return new SettingsPack(folder);
    }

    /// <summary>The database this pack loads into, through the module that brings the engine's def type.</summary>
    internal DefDatabase Loaded()
    {
        using var packs = PackSet.Open([_folder.FullName]);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(new EngineDefsModule()), new RuleValueCatalogue([]));
        return load.Database
            ?? throw new InvalidOperationException(
                "The settings pack did not load: " + string.Join("; ", load.Errors));
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private static string Def(string name, int chunkSize) => string.Create(
        CultureInfo.InvariantCulture,
        $$"""
        {
          "type": "{{EngineDefsModule.WorldSettingsType}}",
          "id": "{{PackId}}:{{name}}",
          "chunkSize": {{chunkSize}},
          "storeHashInterval": 3,
          "commandCapacity": 32,
          "commandPayloadByteCapacity": 512,
          "commandPayloadByteLimit": 48,
          "eventCapacity": 24
        }
        """);
}
