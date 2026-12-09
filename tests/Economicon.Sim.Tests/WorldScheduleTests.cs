// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldScheduleTests
{
    private const string Core = ScheduleFixture.Core;
    private const string Engine = ScheduleFixture.Engine;
    private const string Mod = ScheduleFixture.Mod;

    private static readonly string[] OnePerPhase = ["p:e", "p:d", "p:c", "p:b", "p:a"];

    private static readonly SystemPhase[] EveryPhaseAModuleMayUse =
    [
        SystemPhase.ApplyCommands,
        SystemPhase.PreUpdate,
        SystemPhase.Update,
        SystemPhase.PostUpdate,
        SystemPhase.Publish,
    ];

    [Test]
    public void Build_WithASystemInEachPhaseAModuleMayUse_SchedulesThePhasesInTheirFixedOrder()
    {
        // Named so that ID order and phase order disagree: by ID alone this would run backwards.
        var world = new WorldBuilder([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("p:e", SystemPhase.ApplyCommands),
            ScheduleFixture.System("p:d", SystemPhase.PreUpdate),
            ScheduleFixture.System("p:c", SystemPhase.Update),
            ScheduleFixture.System("p:b", SystemPhase.PostUpdate),
            ScheduleFixture.System("p:a", SystemPhase.Publish),
        ])]).Build();

        Assert.That(ScheduledIds(world), Is.EqualTo(OnePerPhase));
    }

    [Test]
    public void Build_WithASystemInEachPhaseAModuleMayUse_SchedulesEachOneUnderItsOwnPhase()
    {
        var world = new WorldBuilder([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("p:e", SystemPhase.ApplyCommands),
            ScheduleFixture.System("p:d", SystemPhase.PreUpdate),
            ScheduleFixture.System("p:c", SystemPhase.Update),
            ScheduleFixture.System("p:b", SystemPhase.PostUpdate),
            ScheduleFixture.System("p:a", SystemPhase.Publish),
        ])]).Build();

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
        var world = new WorldBuilder(ScheduleFixture.Modules(first, second, third)).Build();

        Assert.That(ScheduledIds(world), Is.EqualTo(ScheduleFixture.ExpectedOrder));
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
        var world = new WorldBuilder(ScheduleFixture.Modules(first, second, third, inReverse: true)).Build();

        Assert.That(ScheduledIds(world), Is.EqualTo(ScheduleFixture.ExpectedOrder));
    }

    [Test]
    public void Build_WithNoSystems_SchedulesNone()
    {
        var world = new WorldBuilder([new SystemsModule("a:mod", [])]).Build();

        Assert.That(world.SystemCount, Is.Zero);
    }

    [Test]
    public void Advance_WithSystemsInManyPhases_RunsThemInTheOrderTheWorldSchedulesThem()
    {
        var ran = new List<NamespacedId>();
        var world = new WorldBuilder(ScheduleFixture.Modules(Core, Engine, Mod, run: new RecordingSystem(ran))).Build();

        world.Advance();

        Assert.That(ran.Select(id => id.ToString()), Is.EqualTo(ScheduleFixture.ExpectedOrder));
    }

    [Test]
    public void Advance_Twice_RunsEverySystemOnceATick()
    {
        var ran = new List<NamespacedId>();
        var world = new WorldBuilder(ScheduleFixture.Modules(Core, Engine, Mod, run: new RecordingSystem(ran))).Build();

        world.Advance();
        world.Advance();

        Assert.That(ran, Has.Count.EqualTo(2 * ScheduleFixture.ExpectedOrder.Length));
    }

    [Test]
    public void Advance_WithASystem_RunsItOnTheThreadThatAdvanced()
    {
        var ran = new List<NamespacedId>();
        var system = new RecordingSystem(ran);
        var world = new WorldBuilder([ModuleOfOneRecordingSystem(system)]).Build();

        world.Advance();

        Assert.That(system.Thread, Is.EqualTo(Environment.CurrentManagedThreadId));
    }

    [Test]
    public void Advance_OfANewWorld_HandsItsSystemsTickZero()
    {
        var ran = new List<NamespacedId>();
        var system = new RecordingSystem(ran);
        var world = new WorldBuilder([ModuleOfOneRecordingSystem(system)]).Build();

        world.Advance();

        Assert.That(system.LastTick, Is.Zero);
    }

    [Test]
    public void Advance_Twice_HandsItsSystemsTheSecondTicksNumber()
    {
        var ran = new List<NamespacedId>();
        var system = new RecordingSystem(ran);
        var world = new WorldBuilder([ModuleOfOneRecordingSystem(system)]).Build();

        world.Advance();
        world.Advance();

        Assert.That(system.LastTick, Is.EqualTo(1));
    }

    [Test]
    public void Tick_AfterTwoAdvances_IsTwo()
    {
        var world = new WorldBuilder([new SystemsModule("a:mod", [])]).Build();

        world.Advance();
        world.Advance();

        Assert.That(world.Tick, Is.EqualTo(2));
    }

    [Test]
    public void GetSystem_PastTheLastSystem_Throws()
    {
        var world = new WorldBuilder([new SystemsModule("a:mod", [])]).Build();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetSystem(0));
    }

    private static SystemsModule ModuleOfOneRecordingSystem(RecordingSystem system) =>
        new SystemsModule("a:mod", [new SystemDeclaration(new NamespacedId("a:one"), SystemPhase.Update, system)]);

    private static IEnumerable<string> ScheduledIds(World world) =>
        Enumerable.Range(0, world.SystemCount).Select(order => world.GetSystem(order).ToString());

    private static IEnumerable<SystemPhase> ScheduledPhases(World world) =>
        Enumerable.Range(0, world.SystemCount).Select(world.GetPhase);
}
