// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldBuilderModuleTests
{
    // One order is possible for these three: 'a:aaa' depends on 'a:zzz', so it comes last however low its ID
    // is, and 'a:mmm' and 'a:zzz' depend on nothing, so the lower ID of the two goes first.
    private const string Aaa = "a:aaa";
    private const string Mmm = "a:mmm";
    private const string Zzz = "a:zzz";

    [TestCase(Aaa, Mmm, Zzz)]
    [TestCase(Aaa, Zzz, Mmm)]
    [TestCase(Mmm, Aaa, Zzz)]
    [TestCase(Mmm, Zzz, Aaa)]
    [TestCase(Zzz, Aaa, Mmm)]
    [TestCase(Zzz, Mmm, Aaa)]
    public void Build_WithModulesInAnyOrder_RegistersInDependencyOrderThenById(string first, string second, string third)
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();
        var builder = host.Builder(ModulesNamed(registered, first, second, third));

        builder.Build();

        Assert.That(registered, Is.EqualTo(new[] { new NamespacedId(Mmm), new NamespacedId(Zzz), new NamespacedId(Aaa) }));
    }

    [Test]
    public void Build_WithThreeModules_CallsEachModulesRegisterExactlyOnce()
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();
        var modules = ModulesNamed(registered, Aaa, Mmm, Zzz);

        host.Build(modules);

        Assert.That(modules.Select(module => ((RecordingModule)module).RegisterCalls), Is.All.EqualTo(1));
    }

    [Test]
    public void Build_WhenAModuleRegisters_TheBuilderNamesThatModule()
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();
        var module = new RecordingModule(Mmm, registered);

        host.Build([module]);

        Assert.That(module.RegisteringModule, Is.EqualTo(new NamespacedId(Mmm)));
    }

    [Test]
    public void Build_WithModules_ReturnsAWorld()
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();

        var world = host.Build(ModulesNamed(registered, Aaa, Mmm, Zzz));

        Assert.That(world, Is.Not.Null);
    }

    // 'a:aaa' is the only one of the three with a dependency, on 'a:zzz'.
    private static IReadOnlyList<IModule> ModulesNamed(List<NamespacedId> registered, params string[] ids) =>
        [.. ids.Select(id => string.Equals(id, Aaa, StringComparison.Ordinal)
            ? new RecordingModule(id, registered, Zzz)
            : new RecordingModule(id, registered))];
}
