// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

public class RuleValueCatalogueTests
{
    [Test]
    public void TryFind_ARegisteredName_GivesTheValueAsRegistered()
    {
        var stock = new RuleValue("sample.stock", RuleValueType.Whole) { Readable = true, AcceptsAdd = true };
        var catalogue = new RuleValueCatalogue([new RuleValue("sample.price", RuleValueType.Fixed64), stock]);

        var found = catalogue.TryFind("sample.stock", out var value);

        Assert.Multiple(() =>
        {
            Assert.That(found, Is.True);
            Assert.That(value, Is.SameAs(stock));
        });
    }

    [TestCase("sample.stok")]
    [TestCase("sample")]
    [TestCase("Sample.Stock")]
    public void TryFind_ANameNobodyRegistered_FindsNothing(string name)
    {
        var catalogue = new RuleValueCatalogue([new RuleValue("sample.stock", RuleValueType.Whole)]);

        var found = catalogue.TryFind(name, out var value);

        Assert.Multiple(() =>
        {
            Assert.That(found, Is.False);
            Assert.That(value, Is.Null);
        });
    }

    [Test]
    public void New_AValueWithNothingAllowed_MayDoNothing()
    {
        var value = new RuleValue("sample.stock", RuleValueType.Whole);

        Assert.Multiple(() =>
        {
            Assert.That(value.Readable, Is.False);
            Assert.That(value.Writable, Is.False);
            Assert.That(value.AcceptsAdd, Is.False);
            Assert.That(value.AcceptsMultiply, Is.False);
        });
    }

    [TestCase("")]
    [TestCase(" sample.stock")]
    [TestCase("sample stock")]
    [TestCase("sample..stock")]
    [TestCase("sample.")]
    [TestCase("1sample")]
    [TestCase("sample-stock")]
    [TestCase("and")]
    [TestCase("true")]
    [TestCase("self")]
    [TestCase("self.base")]
    [TestCase("sample.stock + 1")]
    public void New_ANameNoRuleCouldWrite_IsRefusedByName(string name)
    {
        var values = new[] { new RuleValue(name, RuleValueType.Whole) };

        Assert.That(
            () => new RuleValueCatalogue(values),
            Throws.ArgumentException.With.Message.Contains($"'{name}'"));
    }

    [Test]
    public void New_ANameRegisteredTwice_IsRefusedByName()
    {
        var values = new[]
        {
            new RuleValue("sample.stock", RuleValueType.Whole),
            new RuleValue("sample.stock", RuleValueType.Fixed64),
        };

        Assert.That(
            () => new RuleValueCatalogue(values),
            Throws.ArgumentException.With.Message.Contains("'sample.stock' is registered twice"));
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public void New_ABoolThatAcceptsAddOrMultiply_IsRefused(bool acceptsAdd, bool acceptsMultiply)
    {
        var values = new[]
        {
            new RuleValue("sample.closed", RuleValueType.Bool) { AcceptsAdd = acceptsAdd, AcceptsMultiply = acceptsMultiply },
        };

        Assert.That(
            () => new RuleValueCatalogue(values),
            Throws.ArgumentException.With.Message.Contains("'sample.closed' is a bool"));
    }
}
