// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Stage (d) of a content load, through the one public call a game makes: the rules the defs carry are parsed,
/// checked and compiled at load, every fault names the pack, the file, the line and the def it is about, and
/// the compiled rules are held with the loaded content.
/// </summary>
public class RuleStageTests
{
    private const string Defs = "defs/ruled.json";

    private static readonly string[] TheThreeRuleFields = ["output", "amount", "active"];

    private static readonly string[] TheOneModifier = ["modifiers[0]"];

    private static readonly string[] TheOneEffect = ["effects[0]"];

    private static readonly string[] TheDefTypeTheDefAndTheField =
        ["sample:ruled", "sample:ruled-001", "output"];

    private static readonly string[] TheSecondFileThenTheFirst = ["defs/more.json", Defs];

    private static readonly string[] TheTwoItemsOfTheList = ["amounts[0]", "amounts[1]"];

    private static readonly int[] TheEarlierLineThenTheLater = [8, 9];

    private static readonly RuleValueCatalogue Registered = new(
    [
        new RuleValue("sample.rate", RuleValueType.Fixed64) { Readable = true, AcceptsAdd = true, AcceptsMultiply = true },
        new RuleValue("sample.stock", RuleValueType.Whole) { Readable = true, Writable = true, AcceptsAdd = true },
        new RuleValue("sample.closed", RuleValueType.Bool) { Readable = true, Writable = true },
        new RuleValue("sample.secret", RuleValueType.Whole) { Writable = true },
    ]);

    [Test]
    public void Of_ADefWithEveryKindOfRule_CompilesThemAllAndKeepsThemWithTheContent()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith(EveryKindOfRule));

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Rules.Count, Is.EqualTo(5), "two formulas, a condition, a modifier and an effect");
            Assert.That(load.Rules.Rules.Select(rule => rule.Field), Is.EqualTo(TheThreeRuleFields));
            Assert.That(load.Rules.Rules[0].Kind, Is.EqualTo(RuleFieldKind.Formula));
            Assert.That(load.Rules.Rules[2].Kind, Is.EqualTo(RuleFieldKind.Condition));
            Assert.That(load.Rules.Rules[0].Def, Is.EqualTo(new NamespacedId("sample:ruled-001")));
            Assert.That(load.Rules.Modifiers.Select(each => each.Field), Is.EqualTo(TheOneModifier));
            Assert.That(load.Rules.Effects.Select(each => each.Field), Is.EqualTo(TheOneEffect));
        });
    }

    [Test]
    public void TryFind_ADefAndAFieldARuleWasWrittenOn_GivesThatRule()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith(EveryKindOfRule));

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Rules.TryFind(Rules.Id, "output", out var output), Is.True);
            Assert.That(output, Is.SameAs(load.Rules.Rules[0].Rule));
            Assert.That(load.Rules.TryFind(Rules.Id, "active", out var active), Is.True);
            Assert.That(active!.Type, Is.EqualTo(RuleValueType.Bool));
            Assert.That(load.Rules.Values, Is.SameAs(Registered), "the catalogue the rules were checked against");
        });
    }

    [Test]
    public void TryFind_AFieldOrADefNoRuleWasWrittenOn_GivesNothing()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith(EveryKindOfRule));

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Rules.TryFind(Rules.Id, "label", out var unwritten), Is.False);
            Assert.That(unwritten, Is.Null);
            Assert.That(load.Rules.TryFind(new NamespacedId("sample:absent"), "output", out _), Is.False);
        });
    }

    [Test]
    public void Of_ADefWithRules_KeepsWhereEachOneWasWritten()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith(EveryKindOfRule));

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Rules.Rules[0].Where, Is.EqualTo(new RulePosition("base", Defs, 8, 14)));
            Assert.That(load.Rules.Modifiers[0].Modifier.Target.Name, Is.EqualTo("sample.rate"));
            Assert.That(load.Rules.Effects[0].Effect.Kind, Is.EqualTo(RuleEffectKind.Add));
        });
    }

    // Compiled at load, and ready to evaluate: the def's own field is folded in, so the rule gives the same
    // number for every row without the value access being asked for anything.
    [Test]
    public void Of_ARuleOfTheDefsOwnFields_CompilesToARuleThatGivesWhatTheFieldHolds()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith(@"""output"": ""self.base * 2.0"""));

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        var results = Compiled.Evaluate(load.Rules.Rules[0].Rule, SampleRows.OfTheCatalogue, SampleRows.Count);
        Assert.That(results, Is.All.EqualTo(Fixed64.FromRaw(5L << 32).Raw), "two and a half times two");
    }

    // A rule may be an item of a list the def holds, and is then named by its place in that list.
    [Test]
    public void Of_AListOfFormulas_CompilesEachItemUnderItsPlaceInTheList()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith(@"""amounts"": [""self.minimum + 1"", ""2""]"));

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Rules.Rules.Select(rule => rule.Field), Is.EqualTo(TheTwoItemsOfTheList));
            Assert.That(load.Rules.Rules.Select(rule => rule.Rule.Type), Is.All.EqualTo(RuleValueType.Whole));
        });
    }

    // The result a formula must give is the kind of formula its field was declared as, also inside a list:
    // a whole-number formula that gives a Fixed64 is a fault.
    [Test]
    public void Of_AnItemOfAWholeNumberListThatGivesAFixed64_ReportsATypeFaultAtTheItem()
    {
        var load = Loaded(@"""amounts"": [""1"", ""2.5""]");

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.RuleType));
            Assert.That(load.Errors[0].Ids[^1], Is.EqualTo("amounts[1]"));
            Assert.That(load.Errors[0].Message, Does.Contain("a long is expected"));
        });
    }

    [Test]
    public void Of_ADefWhoseRuleIsNotWrittenAsARuleIs_ReportsOneSyntaxFaultAtTheFaultyCharacter()
    {
        var load = Loaded(@"""output"": ""self.base * % 2.0""");

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        var fault = load.Errors[0];
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.RuleSyntax));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Rules));
            Assert.That(fault.Where, Is.EqualTo(new ContentLocation("base", Defs, 8, 26)));
            Assert.That(fault.Ids, Is.EqualTo(TheDefTypeTheDefAndTheField));
            Assert.That(fault.Message, Is.Not.Empty);
        });
    }

    [Test]
    public void Of_ADefWhoseRuleMixesTypes_ReportsOneTypeFaultAtTheOperator()
    {
        var load = Loaded(@"""output"": ""self.base * 2""");

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        var fault = load.Errors[0];
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.RuleType));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Rules));
            Assert.That(fault.Where, Is.EqualTo(new ContentLocation("base", Defs, 8, 24)));
            Assert.That(fault.Ids, Is.EqualTo(TheDefTypeTheDefAndTheField));
        });
    }

    [TestCase(@"""output"": ""self.nope * 2.0""", "has no field 'nope'")]
    [TestCase(@"""output"": ""self.label""", "the field 'label' of 'sample:ruled'")]
    [TestCase(@"""amount"": ""sample.secret + 1""", "rules may not read it")]
    [TestCase(@"""modifiers"": [{ ""target"": ""sample.stock"", ""kind"": ""multiply"", ""value"": ""1"" }]",
        "does not accept 'multiply'")]
    [TestCase(@"""modifiers"": [{ ""target"": ""sample.closed"", ""kind"": ""add"", ""value"": ""sample.closed"" }]",
        "is a bool; a modifier only changes numbers")]
    [TestCase(@"""modifiers"": [{ ""target"": ""sample.rate"", ""kind"": ""scale"", ""value"": ""1.0"" }]",
        "is not a kind here")]
    [TestCase(@"""effects"": [{ ""target"": ""sample.rate"", ""kind"": ""set"", ""value"": ""1.0"" }]",
        "effects may not change it")]
    [TestCase(@"""effects"": [{ ""target"": ""sample.stock"", ""kind"": ""set"", ""value"": ""1.0"" }]",
        "but 'sample.stock' is a long")]
    [TestCase(@"""effects"": [{ ""target"": ""sample.closed"", ""kind"": ""add"", ""value"": ""sample.closed"" }]",
        "is a bool; use 'set'")]
    [TestCase(@"""active"": ""sample.stock""", "a condition must be a bool")]
    public void Of_ADefWhoseRuleCannotMeanWhatItSays_ReportsATypeFaultSayingWhy(string written, string said)
    {
        var load = Loaded(written);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.RuleType));
            Assert.That(load.Errors[0].Stage, Is.EqualTo(ContentStage.Rules));
            Assert.That(load.Errors[0].Message, Does.Contain(said));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo("base"));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Defs));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(8));
            Assert.That(load.Errors[0].Ids[0], Is.EqualTo("sample:ruled"), "the def type");
            Assert.That(load.Errors[0].Ids[1], Is.EqualTo("sample:ruled-001"), "the def");
        });
    }

    // A rule lives in a JSON string, so a character written as an escape is one character of the rule and
    // several columns of the file: the fault after it is at the column of the faulty character itself
    // (progress.md, T8). Here the '*' is written as an escape of six columns.
    [Test]
    public void Of_ARuleWithAnEscapeBeforeTheFault_ReportsTheColumnOfTheFaultyCharacterInTheFile()
    {
        var load = Loaded(@"""output"": ""self.rate " + Backslash + @"u002a % 2.0""");

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.RuleSyntax));
            Assert.That(load.Errors[0].Where, Is.EqualTo(new ContentLocation("base", Defs, 8, 31)));
        });
    }

    // One def with two faulty rules reports them by the line each is on, whatever order its def type
    // declares the two fields in.
    [Test]
    public void Of_ADefWithTwoFaultyRules_ReportsThemByTheLineEachIsOn()
    {
        var load = Loaded(
            """
            "active": "self.base",
              "output": "self.base * 2"
            """);

        Assert.That(load.Errors, Has.Length.EqualTo(2), Faults(load));
        Assert.That(load.Errors.Select(fault => fault.Where.Line), Is.EqualTo(TheEarlierLineThenTheLater));
    }

    // A fault in a rule means nothing loads, as a fault of any stage does.
    [Test]
    public void Of_ADefWithAFaultyRule_LoadsNoDefAndNoRule()
    {
        var load = Loaded(@"""output"": ""self.base * 2""");

        Assert.Multiple(() =>
        {
            Assert.That(load.Defs, Is.Empty);
            Assert.That(load.Rules.Count, Is.Zero);
            Assert.That(load.DefsChecked, Is.True);
        });
    }

    // Stage (d) runs only when binding found nothing: a def that did not bind has no fields for its own
    // rules to read, so a rule fault of it would be a follow-on of the binding fault.
    [Test]
    public void Of_ADefWithABindingFaultAndARuleFaultToo_ReportsOnlyTheBindingFault()
    {
        var load = Loaded(@"""output"": ""self.base * 2"", ""nope"": 1");

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.That(load.Errors[0].Stage, Is.EqualTo(ContentStage.Binding));
    }

    [Test]
    public void Of_TwoDefsEachWithAFaultyRule_ReportsBothInOneRun()
    {
        using var folder = TestFolder.Create();
        folder.Write("base/pack.json", Manifest);
        folder.Write($"base/{Defs}", $"[{ADefWith(@"""output"": ""self.base * 2""")}]");
        folder.Write(
            "base/defs/more.json",
            $"[{ADefWith(@"""active"": ""self.base""").Replace("ruled-001", "ruled-002", StringComparison.Ordinal)}]");
        using var packs = PackSet.Open([folder.PathOf("base")]);

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors.Select(fault => fault.Kind), Is.All.EqualTo(ContentErrorKind.RuleType));
        Assert.That(load.Errors.Select(fault => fault.Where.Path), Is.EqualTo(TheSecondFileThenTheFirst));
    }

    // With no value registered, a rule that reads only its own def's fields still loads: that is what the
    // econ tool validates packs with (goal.md, *Risks*).
    [Test]
    public void Of_ARuleOfTheDefsOwnFieldsWithAnEmptyCatalogue_Loads()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith(@"""output"": ""self.base * 2.0"""));

        var load = ContentLoad.Of(packs, Rules.Registered(), new RuleValueCatalogue([]));

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.That(load.Rules.Count, Is.EqualTo(1));
    }

    [Test]
    public void Of_AModifierWithAnEmptyCatalogue_ReportsTheTargetAsAValueNothingRegistered()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(
            folder,
            ADefWith(@"""modifiers"": [{ ""target"": ""sample.rate"", ""kind"": ""add"", ""value"": ""1.0"" }]"));

        var load = ContentLoad.Of(packs, Rules.Registered(), new RuleValueCatalogue([]));

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.RuleType));
            Assert.That(load.Errors[0].Message, Does.Contain("no value named 'sample.rate' is registered"));
        });
    }

    private const string Manifest = """
        {
          "id": "base",
          "version": "1.0.0",
          "gameVersions": "(,)"
        }
        """;

    private const string EveryKindOfRule = """
        "output": "self.base * 2.0",
          "amount": "self.minimum + 1",
          "active": "not self.closed and sample.stock > 0",
          "modifiers": [{ "target": "sample.rate", "kind": "add", "value": "self.base" }],
          "effects": [{ "target": "sample.stock", "kind": "add", "value": "-self.minimum", "when": "sample.closed" }]
        """;

    /// <summary>
    /// A backslash, written as its own code point so that nothing between this file and the compiler reads
    /// what follows it as an escape.
    /// </summary>
    private static string Backslash => ((char)92).ToString();

    private static ContentLoad Loaded(string rules)
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith(rules));
        return ContentLoad.Of(packs, Rules.Registered(), Registered);
    }

    private static PackSet Opened(TestFolder folder, string def)
    {
        folder.Write("base/pack.json", Manifest);
        folder.Write($"base/{Defs}", $"[{def}]");
        return PackSet.Open([folder.PathOf("base")]);
    }

    // The rules go on line 8 onwards, after the fields every def of this type must write.
    private static string ADefWith(string rules) => $$"""
        {
          "type": "sample:ruled",
          "id": "sample:ruled-001",
          "base": 2.5,
          "minimum": 4,
          "closed": false,
          "label": "a thing",
          {{rules}}
        }
        """;

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.ToString()));
}
