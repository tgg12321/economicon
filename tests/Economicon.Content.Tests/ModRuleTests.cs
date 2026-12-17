// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// The moddability proof for rules (design principle 3): a data-only mod pack, loaded after the sample base
/// pack, adds a def of the base pack's own def type carrying a rule of its own. Both rules go through the one
/// public load call, are compiled by the same stage and evaluate the same way; nothing about the load says
/// which pack a rule came from except the place each fault and each step carries.
/// </summary>
public class ModRuleTests
{
    /// <summary>What the mod pack calls itself. Nothing outside this file knows it.</summary>
    private const string ModId = "rulesmod";

    private const string ModDefs = "defs/ruled-things.json";

    private const string Manifest = $$"""
        {
          "id": "{{ModId}}",
          "version": "1.0.0",
          "gameVersions": "(,)",
          "dependencies": ["sample"]
        }
        """;

    private static readonly NamespacedId TheBasePacksRuledDef = new("sample:thing-001");

    private static readonly NamespacedId TheModsRuledDef = new($"{ModId}:thing-001");

    private static readonly NamespacedId[] TheBasePacksDefThenTheMods =
        [TheBasePacksRuledDef, TheModsRuledDef];

    private static readonly string[] TheBasePackThenTheMod = ["sample", ModId];

    private static readonly Fixed64 TwoAndAQuarter = Fixed64.FromRaw(9L << 30);

    // The values a rule may read are a game's modules' to register, and no module runs here: both rules read
    // nothing but the fields of the def that carries them.
    private static readonly RuleValueCatalogue NothingRegistered = new([]);

    [Test]
    public void Of_ARuleInAModLoadedAfterTheBasePack_IsCompiledBesideTheBasePacksOwnRule()
    {
        using var folder = TestFolder.Create();
        var load = Loaded(folder, AThingWith(@"""output"": ""self.rate * 3.0 - 1.0"""));

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Rules.Rules.Select(rule => rule.Def), Is.EqualTo(TheBasePacksDefThenTheMods));
            Assert.That(load.Rules.Rules.Select(rule => rule.Where.Pack), Is.EqualTo(TheBasePackThenTheMod));
            Assert.That(load.Rules.Rules[1].Field, Is.EqualTo("output"));
            Assert.That(load.Rules.Rules[1].Kind, Is.EqualTo(RuleFieldKind.Formula));
            Assert.That(load.Rules.Rules[1].Where.File, Is.EqualTo(ModDefs));
            Assert.That(load.Rules.Rules[1].Where.Line, Is.EqualTo(8), "the line the mod wrote the rule on");
        });
    }

    // Each rule gives what the same arithmetic written in C# over its own def's field gives, so the mod's
    // rule is evaluated by the engine's one evaluator and not by anything of its own.
    [Test]
    public void Of_ARuleInAModAndOneInTheBasePack_BothEvaluateToWhatTheirDefsFieldGives()
    {
        using var folder = TestFolder.Create();
        var load = Loaded(folder, AThingWith(@"""output"": ""self.rate * 3.0 - 1.0"""));

        Assert.That(load.Errors, Is.Empty, Faults(load));
        var basePacks = Evaluated(load, TheBasePacksRuledDef);
        var mods = Evaluated(load, TheModsRuledDef);
        Assert.Multiple(() =>
        {
            Assert.That(
                basePacks,
                Is.EqualTo(((RateOf(load, TheBasePacksRuledDef) * Two) + DMath.Sqrt(RateOf(load, TheBasePacksRuledDef))).Raw),
                "a half doubled, plus the square root of a half");
            Assert.That(
                mods,
                Is.EqualTo(((TwoAndAQuarter * Three) - Fixed64.One).Raw),
                "two and a quarter times three, less one");
        });
    }

    [Test]
    public void Of_ABrokenRuleInAMod_ReportsItWithTheModsPackFileAndLine()
    {
        using var folder = TestFolder.Create();
        var load = Loaded(folder, AThingWith(@"""output"": ""self.rate * % 3.0"""));

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        var fault = load.Errors[0];
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.RuleSyntax));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Rules));
            Assert.That(fault.Where.Pack, Is.EqualTo(ModId));
            Assert.That(fault.Where.Path, Is.EqualTo(ModDefs));
            Assert.That(fault.Where.Line, Is.EqualTo(8));
            Assert.That(fault.Ids, Does.Contain(TheModsRuledDef.ToString()));
        });
    }

    private static Fixed64 Two => Fixed64.FromRaw(2L << 32);

    private static Fixed64 Three => Fixed64.FromRaw(3L << 32);

    /// <summary>The sample base pack and the mod, opened and loaded through the calls a game makes.</summary>
    private static ContentLoad Loaded(TestFolder folder, string def)
    {
        folder.Write($"mod/{PackManifest.FileName}", Manifest);
        folder.Write($"mod/{ModDefs}", $"[{def}]");
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        using var packs = PackSet.Open([BasePack.Folder, folder.PathOf("mod")]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        return ContentLoad.Of(packs, registry, NothingRegistered);
    }

    /// <summary>The rule of one def, evaluated for one row through the engine's own evaluator.</summary>
    private static long Evaluated(ContentLoad load, NamespacedId def)
    {
        var rule = load.Rules.Rules.Single(each => each.Def == def).Rule;
        var (results, failures) = Compiled.Run(rule, SampleRows.OfTheCatalogue, 1);
        Assert.That(failures[0], Is.Zero, "the rule has a result for the row");
        return results[0];
    }

    private static Fixed64 RateOf(ContentLoad load, NamespacedId def) =>
        ((SampleBasePack.ThingDef)load.Defs.Single(bound => bound.Id == def).Value).Rate;

    // A def of the base pack's own def type, under the mod's own name: a data-only mod adds content of the
    // kinds the base game declared. The rule goes on line 8, after the fields every thing must write.
    private static string AThingWith(string rule) => $$"""
        {
          "type": "sample:thing",
          "id": "{{TheModsRuledDef}}",
          "count": 3,
          "rate": 2.25,
          "enabled": true,
          "label": "a thing a mod adds",
          {{rule}},
          "needs": "sample:thing-001",
          "steps": [1],
          "measure": { "weight": 0.5, "limit": 2 }
        }
        """;

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.ToString()));
}
