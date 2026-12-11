// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldSystemTimeTests
{
    private const string Fast = "a:fast";
    private const string Slow = "a:slow";
    private const long FastUnits = 7;
    private const long SlowUnits = 11;

    // Where the two systems come in the run order: the engine's command step is the first system of every
    // world.
    private const int FastOrder = 1;
    private const int SlowOrder = 2;

    [Test]
    public void Advance_WithSystemsThatTakeKnownTime_RecordsWhatEachOfThemTook()
    {
        using var host = new WorldHost();
        var world = host.Build([Work(host)]);

        world.Advance();

        Assert.That(world.TimedTickCount, Is.EqualTo(1));
        Assert.That(world.GetSystemTime(order: FastOrder, timedTick: 0), Is.EqualTo(FastUnits));
        Assert.That(world.GetSystemTime(order: SlowOrder, timedTick: 0), Is.EqualTo(SlowUnits));
    }

    [Test]
    public void Advance_Twice_KeepsTheTimesOfBothTicks()
    {
        using var host = new WorldHost();
        var world = host.Build([Work(host)]);

        world.Advance();
        world.Advance();

        Assert.That(world.TimedTickCount, Is.EqualTo(2));
        Assert.That(world.GetSystemTime(order: FastOrder, timedTick: 0), Is.EqualTo(FastUnits));
        Assert.That(world.GetSystemTime(order: FastOrder, timedTick: 1), Is.EqualTo(FastUnits * 2));
        Assert.That(world.GetSystemTime(order: SlowOrder, timedTick: 1), Is.EqualTo(SlowUnits * 2));
    }

    [Test]
    public void Advance_MoreTicksThanTheWorldKeeps_HoldsTheLatestTicksTimes()
    {
        using var host = new WorldHost(timedTicks: 2);
        var world = host.Build([Work(host)]);

        world.Advance();
        world.Advance();
        world.Advance();

        // The oldest tick held is now tick 1, so the first times read back are the second tick's.
        Assert.That(world.TimedTickCount, Is.EqualTo(2));
        Assert.That(world.GetSystemTime(order: FastOrder, timedTick: 0), Is.EqualTo(FastUnits * 2));
        Assert.That(world.GetSystemTime(order: FastOrder, timedTick: 1), Is.EqualTo(FastUnits * 3));
    }

    [Test]
    public void Advance_WithASystem_OpensAZoneNamedByItsIdAroundIt()
    {
        using var host = new WorldHost();
        var world = host.Build([Work(host)]);

        world.Advance();

        // One zone a system, the engine's command step among them.
        Assert.That(host.Profiler.RecordCount, Is.EqualTo(SlowOrder + 1));
        Assert.That(host.Profiler.GetRecord(FastOrder).Name, Is.EqualTo(Fast));
        Assert.That(host.Profiler.GetRecord(SlowOrder).Name, Is.EqualTo(Slow));
        Assert.That(host.Profiler.GetRecord(SlowOrder).Duration, Is.EqualTo(SlowUnits));
    }

    [Test]
    public void GetSystemTime_PastTheTicksTheWorldHolds_Throws()
    {
        using var host = new WorldHost();
        var world = host.Build([Work(host)]);

        world.Advance();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetSystemTime(order: FastOrder, timedTick: 1));
    }

    [Test]
    public void GetSystemTime_OfASystemTheScheduleDoesNotHave_Throws()
    {
        using var host = new WorldHost();
        var world = host.Build([Work(host)]);

        world.Advance();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetSystemTime(order: SlowOrder + 1, timedTick: 0));
    }

    [Test]
    public void Build_WhenTheTimesOfEverySystemWouldNotFitAnInt_IsALoadErrorNamingBothNumbers()
    {
        // Even two systems over this many ticks is one value more than an array holds, and the world has a
        // third: the engine's command step.
        const int tooManyTicks = (int.MaxValue / 2) + 1;
        using var host = new WorldHost(timedTicks: tooManyTicks);

        var thrown = Assert.Throws<WorldLoadException>(() => host.Build([Work(host)]));

        Assert.That(thrown!.Message, Does.Contain("1073741824"));
        Assert.That(thrown.Message, Does.Contain("3 systems"));
    }

    [Test]
    public void Build_WhenTheWorldWouldKeepNoTicksOfTimes_IsALoadErrorBeforeAnyModuleRegisters()
    {
        using var host = new WorldHost(timedTicks: 0);
        var module = new RecordingModule("a:one", []);

        var thrown = Assert.Throws<WorldLoadException>(() => host.Build([module]));

        Assert.That(thrown!.Message, Does.Contain("at least one tick"));

        // What the host itself got wrong is caught before a module's code gets to run.
        Assert.That(module.RegisterCalls, Is.Zero);
    }

    private static ClockWorkModule Work(WorldHost host) =>
        new(host.Time, (Fast, SystemPhase.Update, FastUnits), (Slow, SystemPhase.Update, SlowUnits));
}
