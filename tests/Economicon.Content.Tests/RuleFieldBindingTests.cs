// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A def file's rule fields as the binder leaves them: the text of each rule, the parts of a modifier and an
/// effect, and the pack, file and line of every one of them. Nothing is parsed here - that is stage (d) -
/// so these say only that a rule reaches it with its place.
/// </summary>
public class RuleFieldBindingTests
{
    private const string EveryKindOfRule = """
        [
          {
            "base": 2.5,
            "minimum": 4,
            "closed": false,
            "label": "a thing",
            "output": "self.base * 2.0",
            "amount": "self.minimum + 1",
            "active": "not self.closed",
            "modifiers": [
              { "target": "sample.rate", "kind": "add", "value": "self.base" },
              { "target": "sample.rate", "kind": "multiply", "value": "1.25", "when": "self.minimum > 0" }
            ],
            "effects": [
              { "target": "sample.stock", "kind": "add", "value": "-self.minimum" }
            ]
          }
        ]
        """;

    [Test]
    public void Bind_ADefWithAFormulaAConditionAModifierAndAnEffect_KeepsEachRuleAsItWasWritten()
    {
        var faults = new List<ContentError>();

        var def = (RuleDef)Rules.Bind(EveryKindOfRule, faults)!.Value;

        Assert.That(faults, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(def.Output!.Text, Is.EqualTo("self.base * 2.0"));
            Assert.That(def.Amount!.Text, Is.EqualTo("self.minimum + 1"));
            Assert.That(def.Active!.Text, Is.EqualTo("not self.closed"));
            Assert.That(def.Modifiers!, Has.Count.EqualTo(2));
            Assert.That(def.Modifiers![0].Target, Is.EqualTo("sample.rate"));
            Assert.That(def.Modifiers![0].Kind, Is.EqualTo("add"));
            Assert.That(def.Modifiers![0].Value.Text, Is.EqualTo("self.base"));
            Assert.That(def.Modifiers![0].When, Is.Null, "a modifier that always applies has no gate");
            Assert.That(def.Modifiers![1].When!.Text, Is.EqualTo("self.minimum > 0"));
            Assert.That(def.Effects!, Has.Count.EqualTo(1));
            Assert.That(def.Effects![0].Value.Text, Is.EqualTo("-self.minimum"));
        });
    }

    // Every part of a modifier is its own value in the file, so each has a line and a column of its own for
    // an error to point at (progress.md, T1).
    [TestCase("output", 7, 15)]
    [TestCase("active", 9, 15)]
    [TestCase("modifiers[0].target", 11, 19)]
    [TestCase("modifiers[0].kind", 11, 42)]
    [TestCase("modifiers[1].when", 12, 79)]
    [TestCase("effects[0].value", 15, 59)]
    public void Bind_ADefWithRules_KeepsTheLineAndColumnOfEveryRule(string field, int line, int column)
    {
        var faults = new List<ContentError>();

        var bound = Rules.Bind(EveryKindOfRule, faults)!;

        Assert.That(faults, Is.Empty);
        Assert.That(
            bound.WhereOf(field),
            Is.EqualTo(new ContentLocation(ContentFiles.Pack, ContentFiles.Path, line, column)));
    }

    [Test]
    public void Bind_ARuleFieldWrittenAsANumber_IsAFaultSayingARuleIsText()
    {
        var faults = new List<ContentError>();

        Rules.Bind(EveryKindOfRule.Replace("\"self.base * 2.0\"", "2.0", StringComparison.Ordinal), faults);

        Assert.That(faults, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(faults[0].Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(faults[0].Message, Does.Contain("a rule, written as text, was wanted"));
            Assert.That(faults[0].Ids[^1], Is.EqualTo("output"));
        });
    }

    [Test]
    public void Bind_AModifierWithNoTarget_IsAFaultNamingTheFieldThatIsMissing()
    {
        var faults = new List<ContentError>();

        Rules.Bind(
            EveryKindOfRule.Replace("\"target\": \"sample.stock\", ", string.Empty, StringComparison.Ordinal),
            faults);

        Assert.That(faults, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(faults[0].Kind, Is.EqualTo(ContentErrorKind.MissingField));
            Assert.That(faults[0].Ids[^1], Is.EqualTo("effects[0].target"));
        });
    }
}
