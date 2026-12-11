// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldScheduleTests
{
    private const string Core = ScheduleFixture.Core;
    private const string Engine = ScheduleFixture.Engine;
    private const string Mod = ScheduleFixture.Mod;

    // The engine's command step first: it is in every world, ahead of any module's system.
    private static readonly string[] OnePerPhase = [ScheduleFixture.CommandStep, "p:e", "p:d", "p:c", "p:b", "p:a"];
    private static readonly string[] OnlyTheCommandStep = [ScheduleFixture.CommandStep];

    // ApplyCommands twice: the engine's command step, then the module's own system of that phase.
    private static readonly SystemPhase[] EveryPhaseAModuleMayUse =
    [
        SystemPhase.ApplyCommands,
        SystemPhase.ApplyCommands,
        SystemPhase.PreUpdate,
        SystemPhase.Update,
        SystemPhase.PostUpdate,
        SystemPhase.Publish,
    ];

    [Test]
    public void Build_WithASystemInEachPhaseAModuleMayUse_SchedulesThePhasesInTheirFixedOrder()
    {
        using var host = new WorldHost();
        // Named so that ID order and phase order disagree: by ID alone this would run backwards.
        var world = host.Build([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("p:e", SystemPhase.ApplyCommands),
            ScheduleFixture.System("p:d", SystemPhase.PreUpdate),
            ScheduleFixture.System("p:c", SystemPhase.Update),
            ScheduleFixture.System("p:b", SystemPhase.PostUpdate),
            ScheduleFixture.System("p:a", SystemPhase.Publish),
        ])]);

        Assert.That(ScheduledIds(world), Is.EqualTo(OnePerPhase));
    }

    [Test]
    public void Build_WithASystemInEachPhaseAModuleMayUse_SchedulesEachOneUnderItsOwnPhase()
    {
        using var host = new WorldHost();
        var world = host.Build([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("p:e", SystemPhase.ApplyCommands),
            ScheduleFixture.System("p:d", SystemPhase.PreUpdate),
            ScheduleFixture.System("p:c", SystemPhase.Update),
            ScheduleFixture.System("p:b", SystemPhase.PostUpdate),
            ScheduleFixture.System("p:a", SystemPhase.Publish),
        ])]);

        Assert.That(ScheduledPhases(world), Is.EqualTo(EveryPhaseAModuleMayUse));
    }

    [TestCase(Core, Engine, Mod)]
    [TestCase(Core, Mod, Engine)]
    [TestCase(Engine, Core, Mod)]
    [TestCase(Engine, Mod, Core)]
    [TestCase(Mod, Core, Engine)]
    [TestCase(Mod, Engine, Core)]
    public void Build_WithTheModulesInAnyOrder_SchedulesTheSystemsInTheOneOrderTheConstraintsGive(
        string first, string second, string third)
    {
        using var host = new WorldHost();
        var world = host.Build(ScheduleFixture.Modules(first, second, third));

        Assert.That(ScheduledIds(world), Is.EqualTo(ScheduleFixture.ExpectedSchedule));
    }

    [TestCase(Core, Engine, Mod)]
    [TestCase(Core, Mod, Engine)]
    [TestCase(Engine, Core, Mod)]
    [TestCase(Engine, Mod, Core)]
    [TestCase(Mod, Core, Engine)]
    [TestCase(Mod, Engine, Core)]
    public void Build_WithEveryModulesSystemsRegisteredInReverse_SchedulesThemInThatSameOrder(
        string first, string second, string third)
    {
        using var host = new WorldHost();
        var world = host.Build(ScheduleFixture.Modules(first, second, third, inReverse: true));

        Assert.That(ScheduledIds(world), Is.EqualTo(ScheduleFixture.ExpectedSchedule));
    }

    [Test]
    public void Build_WithNoSystems_SchedulesOnlyTheEnginesCommandStep()
    {
        using var host = new WorldHost();
        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.That(ScheduledIds(world), Is.EqualTo(OnlyTheCommandStep));
    }

    [Test]
    public void Advance_WithSystemsInManyPhases_RunsThemInTheOrderTheWorldSchedulesThem()
    {
        using var host = new WorldHost();
        var ran = new List<NamespacedId>();
        var world = host.Build(ScheduleFixture.Modules(Core, Engine, Mod, run: new RecordingSystem(ran)));

        world.Advance();

        Assert.That(ran.Select(id => id.ToString()), Is.EqualTo(ScheduleFixture.ExpectedOrder));
    }

    [Test]
    public void Advance_Twice_RunsEverySystemOnceATick()
    {
        using var host = new WorldHost();
        var ran = new List<NamespacedId>();
        var world = host.Build(ScheduleFixture.Modules(Core, Engine, Mod, run: new RecordingSystem(ran)));

        world.Advance();
        world.Advance();

        Assert.That(ran, Has.Count.EqualTo(2 * ScheduleFixture.ExpectedOrder.Length));
    }

    [Test]
    public void Advance_WithASystem_RunsItOnTheThreadThatAdvanced()
    {
        using var host = new WorldHost();
        var ran = new List<NamespacedId>();
        var system = new RecordingSystem(ran);
        var world = host.Build([ModuleOfOneRecordingSystem(system)]);

        world.Advance();

        Assert.That(system.Thread, Is.EqualTo(Environment.CurrentManagedThreadId));
    }

    [Test]
    public void Advance_OfANewWorld_HandsItsSystemsTickZero()
    {
        using var host = new WorldHost();
        var ran = new List<NamespacedId>();
        var system = new RecordingSystem(ran);
        var world = host.Build([ModuleOfOneRecordingSystem(system)]);

        world.Advance();

        Assert.That(system.LastTick, Is.Zero);
    }

    [Test]
    public void Advance_Twice_HandsItsSystemsTheSecondTicksNumber()
    {
        using var host = new WorldHost();
        var ran = new List<NamespacedId>();
        var system = new RecordingSystem(ran);
        var world = host.Build([ModuleOfOneRecordingSystem(system)]);

        world.Advance();
        world.Advance();

        Assert.That(system.LastTick, Is.EqualTo(1));
    }

    [Test]
    public void Tick_AfterTwoAdvances_IsTwo()
    {
        using var host = new WorldHost();
        var world = host.Build([new SystemsModule("a:mod", [])]);

        world.Advance();
        world.Advance();

        Assert.That(world.Tick, Is.EqualTo(2));
    }

    [Test]
    public void GetSystem_PastTheLastSystem_Throws()
    {
        using var host = new WorldHost();
        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetSystem(world.SystemCount));
    }

    // Which module brought a system is what a report attributes its time to, so a run says where the tick
    // went by module and not only by system.
    [Test]
    public void GetModule_OfEverySystem_NamesTheModuleThatRegisteredIt()
    {
        using var host = new WorldHost();
        var world = host.Build([
            new SystemsModule("a:mod", [new SystemDeclaration(new NamespacedId("a:one"), SystemPhase.Update, new RecordingSystem([]))]),
            new SystemsModule("b:mod", [new SystemDeclaration(new NamespacedId("b:two"), SystemPhase.Update, new RecordingSystem([]))]),
        ]);

        var modules = Enumerable.Range(0, world.SystemCount)
            .Select(order => (world.GetSystem(order).ToString(), world.GetModule(order).ToString()));

        Assert.That(modules, Is.EqualTo(new[]
        {
            (ScheduleFixture.CommandStep, CommandStep.EngineModule), ("a:one", "a:mod"), ("b:two", "b:mod"),
        }));
    }

    [Test]
    public void GetModule_PastTheLastSystem_Throws()
    {
        using var host = new WorldHost();
        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetModule(world.SystemCount));
    }

    private static SystemsModule ModuleOfOneRecordingSystem(RecordingSystem system) =>
        new SystemsModule("a:mod", [new SystemDeclaration(new NamespacedId("a:one"), SystemPhase.Update, system)]);

    private static IEnumerable<string> ScheduledIds(World world) =>
        Enumerable.Range(0, world.SystemCount).Select(order => world.GetSystem(order).ToString());

    private static IEnumerable<SystemPhase> ScheduledPhases(World world) =>
        Enumerable.Range(0, world.SystemCount).Select(world.GetPhase);
}
