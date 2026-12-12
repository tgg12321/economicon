// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// The one way a def type reaches the engine: a module declares it while the modules register, before any
/// world is built, and the registry that pass produces takes nothing afterwards.
/// </summary>
public class ModuleDefTypesTests
{
    [Test]
    public void Of_AModuleThatBringsDefTypes_HoldsTheOnesItRegistered()
    {
        var defTypes = ModuleDefTypes.Of(new SampleModule());

        Assert.That(defTypes.Count, Is.EqualTo(2), "the sample pack's thing and group");
    }

    [Test]
    public void Of_AModuleThatBringsNoDefTypes_HoldsNone()
    {
        var defTypes = ModuleDefTypes.Of(new CountingModule());

        Assert.That(defTypes.Count, Is.Zero);
    }

    [Test]
    public void Of_TwoModulesBringingOneDefTypeIdBetweenThem_IsRefused()
    {
        Assert.That(
            () => ModuleDefTypes.Of(new SampleModule(), new SampleModule()),
            Throws.ArgumentException,
            "both modules register into one registry, which holds one def type per ID");
    }

    [Test]
    public void Add_AfterTheModulesHaveRegistered_IsRefused()
    {
        var defTypes = ModuleDefTypes.Of(new SampleModule());

        Assert.That(
            () => defTypes.Add<ThingDef>(new NamespacedId("late:thing"), SampleDefs.Default),
            Throws.InvalidOperationException);
    }

    [Test]
    public void DefTypeRegistry_FromOutsideTheEngine_CannotBeMadeAtAll()
    {
        Assert.That(
            typeof(DefTypeRegistry).GetConstructors(),
            Is.Empty,
            "a registry comes from the module pass alone, so nothing else can make one to register into");
    }
}
