// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A pack written for one test, holding nothing but tunable-default defs: what a game's base pack gives a
/// module's tunables their starting values through, in the shapes the sample pack cannot hold at once - a
/// value outside a tunable's range, a value of the wrong kind, a default for a tunable no module registered,
/// two defs naming one tunable, and a name that is not a 'pack:name' at all.
/// </summary>
internal sealed class TunableDefaultsPack : IDisposable
{
    private const string PackId = "defaults";

    /// <summary>The names the defs are written under, in the order the test asks for them.</summary>
    private static readonly string[] Names = ["one", "two"];

    private readonly DirectoryInfo _folder;

    private TunableDefaultsPack(DirectoryInfo folder) => _folder = folder;

    /// <summary>A pack giving each named tunable the whole number beside it, and nothing else.</summary>
    internal static TunableDefaultsPack GivingWhole(params (string Tunable, long Value)[] defaults) =>
        Holding(defaults.Select((each, which) =>
            Def(EngineDefsModule.TunableDefaultWholeType, Names[which], each.Tunable, each.Value.ToString(
                CultureInfo.InvariantCulture))));

    /// <summary>
    /// A pack giving one tunable a Fixed64 default, written as the decimal a def file holds it as.
    /// </summary>
    internal static TunableDefaultsPack GivingFixed(string tunable, string value) =>
        Holding([Def(EngineDefsModule.TunableDefaultFixedType, Names[0], tunable, value)]);

    /// <summary>The database this pack loads into, through the module that brings the engine's def types.</summary>
    internal DefDatabase Loaded()
    {
        using var packs = PackSet.Open([_folder.FullName]);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(new EngineDefsModule()), new RuleValueCatalogue([]));
        return load.Database
            ?? throw new InvalidOperationException(
                "The tunable-defaults pack did not load: " + string.Join("; ", load.Errors));
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private static TunableDefaultsPack Holding(IEnumerable<string> defs)
    {
        var folder = Directory.CreateTempSubdirectory("econ-tunable-defaults-pack");
        File.WriteAllText(
            Path.Combine(folder.FullName, PackManifest.FileName),
            $$"""{ "id": "{{PackId}}", "version": "1.0.0", "gameVersions": "(,)" }""");
        Directory.CreateDirectory(Path.Combine(folder.FullName, "defs"));
        File.WriteAllText(
            Path.Combine(folder.FullName, "defs", "tunables.json"),
            "[" + string.Join(",", defs) + "]");
        return new TunableDefaultsPack(folder);
    }

    private static string Def(NamespacedId type, string name, string tunable, string value) =>
        $$"""
        {
          "type": "{{type}}",
          "id": "{{PackId}}:{{name}}",
          "tunable": "{{tunable}}",
          "value": {{value}}
        }
        """;
}
