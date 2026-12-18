// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// The one way a rule value reaches a load: a module declares it while the modules register, before any world
/// is built, and the registry that pass produces takes nothing afterwards.
/// </summary>
public class ModuleRuleValuesTests
{
    private static readonly string[] TheFirstModulesThenTheSeconds =
        ["first.a.rate", "first.a.stock", "a.rate", "a.stock"];

    [Test]
    public void Of_AModuleThatRegistersRuleValues_HoldsTheOnesItRegistered()
    {
        var values = ModuleRuleValues.Of(new RuleValueModule());

        Assert.Multiple(() =>
        {
            Assert.That(values.Values, Has.Length.EqualTo(2));
            Assert.That(values.TryFind(RuleValueModule.Rate, out _), Is.True);
            Assert.That(values.TryFind(RuleValueModule.Stock, out _), Is.True);
        });
    }

    // What a registration states is what the rule stages judge a rule by, so it has to survive the pass.
    [Test]
    public void Of_AModuleThatRegistersRuleValues_KeepsWhatEachValueSaysARuleMayDoWithIt()
    {
        var values = ModuleRuleValues.Of(new RuleValueModule());

        values.TryFind(RuleValueModule.Rate, out var rate);
        values.TryFind(RuleValueModule.Stock, out var stock);
        Assert.Multiple(() =>
        {
            Assert.That((rate!.Readable, rate.Writable, rate.AcceptsAdd, rate.AcceptsMultiply),
                Is.EqualTo((true, false, true, true)));
            Assert.That((stock!.Readable, stock.Writable, stock.AcceptsAdd, stock.AcceptsMultiply),
                Is.EqualTo((true, true, false, false)));
        });
    }

    [Test]
    public void Of_AModuleThatRegistersNoRuleValue_HoldsNone()
    {
        var values = ModuleRuleValues.Of(new SampleModule());

        Assert.That(values.Values, Is.Empty);
    }

    [Test]
    public void Of_ModulesEachRegisteringValues_HoldsThemInModuleOrder()
    {
        var values = ModuleRuleValues.Of(new RuleValueModule(prefix: "first."), new RuleValueModule("b:values"));

        Assert.That(
            values.Values.Select(value => value.Name),
            Is.EqualTo(TheFirstModulesThenTheSeconds).AsCollection,
            "a value's number is its place, so the order the modules registered in is the order it holds");
    }

    [Test]
    public void Of_TwoModulesRegisteringOneValueNameBetweenThem_IsRefusedNamingBothModules()
    {
        Assert.That(
            () => ModuleRuleValues.Of(new RuleValueModule(), new RuleValueModule("b:values")),
            Throws.ArgumentException.With.Message.Contains("a:values").And.Message.Contains("b:values"),
            "two modules writing one value would each think the value was theirs alone");
    }

    [Test]
    public void Add_AfterTheModulesHaveRegistered_IsRefused()
    {
        var module = new RuleValueModule();
        ModuleRuleValues.Of(module);

        Assert.That(
            () => module.Registry!.Add(new RuleValue("a.late", RuleValueType.Whole) { Readable = true }),
            Throws.InvalidOperationException,
            "a value registered after the catalogue was built would have no number in it");
    }

    [Test]
    public void RuleValueRegistry_FromOutsideTheEngine_CannotBeMadeAtAll()
    {
        Assert.That(
            typeof(RuleValueRegistry).GetConstructors(),
            Is.Empty,
            "a registry comes from the module pass alone, so nothing else can make one to register into");
    }
}
