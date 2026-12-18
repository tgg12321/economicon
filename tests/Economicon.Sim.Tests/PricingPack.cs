// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// A pack written for one test, holding two defs of the sample pack's def type, the first with a rule on its
/// fixed-point formula field that names the rule values <see cref="PricingModule"/> registers: the content a
/// world's rules come from, loaded the way a game loads its packs.
/// </summary>
internal sealed class PricingPack : IDisposable
{
    /// <summary>The pack the defs are written under.</summary>
    internal const string PackId = "pricing";

    /// <summary>The def the rule is written on.</summary>
    internal const string Priced = PackId + ":good-001";

    /// <summary>The field the rule is written on, as the def file names it.</summary>
    internal const string Field = "output";

    /// <summary>The rule itself: two of the module's values, a constant and a multiplication.</summary>
    internal const string Rule = "pricing.cost * 2.0 + pricing.freight";

    private const string Other = PackId + ":good-002";

    private readonly DirectoryInfo _folder;

    private PricingPack(DirectoryInfo folder) => _folder = folder;

    /// <summary>A pack whose first def carries <paramref name="rule"/>, or <see cref="Rule"/> by default.</summary>
    internal static PricingPack Writing(string rule = Rule)
    {
        var folder = Directory.CreateTempSubdirectory("econ-pricing-pack");
        File.WriteAllText(
            Path.Combine(folder.FullName, PackManifest.FileName),
            $$"""{ "id": "{{PackId}}", "version": "1.0.0", "gameVersions": "(,)" }""");
        Directory.CreateDirectory(Path.Combine(folder.FullName, "defs"));
        File.WriteAllText(
            Path.Combine(folder.FullName, "defs", "goods.json"),
            "[" + Def(Priced, Other, rule) + "," + Def(Other, Priced, formula: null) + "]");
        return new PricingPack(folder);
    }

    /// <summary>
    /// What this pack loads to, through the sample pack's module, which brings the def type, and the pricing
    /// module, which registers the values its rule names.
    /// </summary>
    internal ContentLoad Loaded(PricingModule pricing)
    {
        using var packs = PackSet.Open([_folder.FullName]);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new SampleModule(), new EngineDefsModule()),
            ModuleRuleValues.Of(pricing));
        return load.Database is null
            ? throw new InvalidOperationException(
                "The pricing pack did not load: " + string.Join("; ", load.Errors))
            : load;
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private static string Def(string id, string needs, string? formula) => $$"""
        {
          "type": "sample:thing",
          "id": "{{id}}",
          "count": 1,
          "rate": 0.5,
          "enabled": true,
          "label": "a priced good",
          "needs": "{{needs}}",
          "steps": [],
          "measure": { "weight": 0.25, "limit": 4 }{{Formula(formula)}}
        }
        """;

    private static string Formula(string? formula) => formula is null
        ? string.Empty
        : $$"""
        ,
          "output": "{{formula}}"
        """;
}
