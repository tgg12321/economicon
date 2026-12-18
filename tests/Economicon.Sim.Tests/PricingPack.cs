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

    /// <summary>The def type the pack's effects are written on, which the pricing module registers.</summary>
    internal const string StockingType = PackId + ":stocking";

    /// <summary>What the pack's first effect sets the stock of every row to.</summary>
    internal const long StockSetTo = 4;

    /// <summary>What its second effect adds, on the rows whose cost its condition accepts.</summary>
    internal const long StockAdded = 3;

    /// <summary>The file the pack's effects are written in, as a failure names it.</summary>
    internal const string StockingFile = "defs/stocking.json";

    /// <summary>What the third effect's rule subtracts from the stock, which the second add makes zero.</summary>
    internal const long StockTheFailingEffectSubtracts = StockSetTo + StockAdded;

    /// <summary>The line the third effect is written on, which a failure of its rule names.</summary>
    internal const int FailingLine = 12;

    private const string Other = PackId + ":good-002";

    private const string Stocking = PackId + ":stocking-001";

    private readonly DirectoryInfo _folder;

    private PricingPack(DirectoryInfo folder) => _folder = folder;

    /// <summary>
    /// A pack whose first def carries <paramref name="rule"/>, or <see cref="Rule"/> by default, and which
    /// writes a def of effects on the stock when the module is going to apply them.
    /// </summary>
    internal static PricingPack Writing(string rule = Rule, PricingEffects effects = PricingEffects.NoneAtAll)
    {
        var folder = Directory.CreateTempSubdirectory("econ-pricing-pack");
        File.WriteAllText(
            Path.Combine(folder.FullName, PackManifest.FileName),
            $$"""{ "id": "{{PackId}}", "version": "1.0.0", "gameVersions": "(,)" }""");
        Directory.CreateDirectory(Path.Combine(folder.FullName, "defs"));
        File.WriteAllText(
            Path.Combine(folder.FullName, "defs", "goods.json"),
            "[" + Def(Priced, Other, rule) + "," + Def(Other, Priced, formula: null) + "]");
        if (effects != PricingEffects.NoneAtAll)
        {
            File.WriteAllText(
                Path.Combine(folder.FullName, StockingFile.Replace('/', Path.DirectorySeparatorChar)),
                "[" + StockingDef(effects == PricingEffects.AndOneThatFails) + "]");
        }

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
            ModuleDefTypes.Of(new SampleModule(), new EngineDefsModule(), pricing),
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

    // A set of the stock on every row and an add on the rows whose cost passes the condition, so one def
    // shows both kinds and shows a condition gating one of them.
    private static string StockingDef(bool andOneThatFails) => $$"""
        {
          "type": "{{StockingType}}",
          "id": "{{Stocking}}",
          "effects": [
            { "target": "{{PricingModule.Stock}}", "kind": "set", "value": "{{StockSetTo}}" },
            {
              "target": "{{PricingModule.Stock}}",
              "kind": "add",
              "value": "{{StockAdded}}",
              "when": "{{PricingModule.Cost}} > 1.0"
            }{{Failing(andOneThatFails)}}
          ]
        }
        """;

    // On the rows the add above reached the stock is 7, so the divisor is zero and the row is abandoned; on
    // the rest it is -3 and the row takes a result. Written on FailingLine, which the failure names.
    private static string Failing(bool andOneThatFails) => andOneThatFails
        ? $$"""
        ,
            { "target": "{{PricingModule.Stock}}", "kind": "add", "value": "100 // ({{PricingModule.Stock}} - {{StockTheFailingEffectSubtracts}})" }
        """
        : string.Empty;

    private static string Formula(string? formula) => formula is null
        ? string.Empty
        : $$"""
        ,
          "output": "{{formula}}"
        """;
}
