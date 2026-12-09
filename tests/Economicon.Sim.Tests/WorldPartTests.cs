// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldPartTests
{
    [Test]
    public void Build_WithAPartAModuleAdded_BuildsItOnceEveryModuleHasRegistered()
    {
        using var host = new WorldHost();
        var part = new TallyPart();

        // Handed in after the module that adds the part, so only building parts last can see its system.
        host.Build(
        [
            new SystemsModule("b:later", [ScheduleFixture.System("b:later-system", SystemPhase.Update)]),
            new TallyModule("a:tally", part, SystemPhase.Update, "a:one"),
        ]);

        Assert.That(
            part.SystemsAtBuild,
            Is.EquivalentTo(new[] { new NamespacedId("a:one"), new NamespacedId("b:later-system") }));
    }

    [Test]
    public void Build_WithAPartAModuleAdded_BuildsItBeforeTheSchedule()
    {
        using var host = new WorldHost();
        var part = new TallyPart();

        var world = host.Build([new TallyModule("a:tally", part, SystemPhase.Update, "a:one")]);

        Assert.That(ScheduledIds(world), Is.EqualTo(new[] { "a:one", TallyPart.Step }));
    }

    [Test]
    public void Advance_WithThePartsSystems_LetsEachReachWhatThePartBuilt()
    {
        using var host = new WorldHost();
        var part = new TallyPart();
        var world = host.Build([new TallyModule("a:tally", part, SystemPhase.Update, "a:one", "a:two")]);

        world.Advance();
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(part.TallyAt(0), Is.EqualTo(2));
            Assert.That(part.TallyAt(1), Is.EqualTo(2));
        });
    }

    [Test]
    public void Build_WithAPartsStep_SchedulesItWhereItsConstraintsPutItInThePhase()
    {
        using var host = new WorldHost();
        // By ID alone the step would run last; its constraints put it between the phase's two systems.
        var part = new TallyPart
        {
            StepAfter = [new NamespacedId("a:one")],
            StepBefore = [new NamespacedId("a:two")],
        };

        var world = host.Build([new TallyModule("a:tally", part, SystemPhase.Publish, "a:one", "a:two")]);

        Assert.That(ScheduledIds(world), Is.EqualTo(new[] { "a:one", TallyPart.Step, "a:two" }));
    }

    [Test]
    public void Advance_WithAPartsStep_RunsItEveryTick()
    {
        using var host = new WorldHost();
        var part = new TallyPart();
        var world = host.Build([new TallyModule("a:tally", part, SystemPhase.Update, "a:one")]);

        world.Advance();
        world.Advance();
        world.Advance();

        Assert.That(part.StepRuns, Is.EqualTo(3));
    }

    [Test]
    public void Build_WithAPartsStepInTheEnginesPhase_SchedulesItThere()
    {
        using var host = new WorldHost();
        var part = new TallyPart { StepPhase = SystemPhase.ApplyStructuralChanges };

        var world = host.Build([new TallyModule("a:tally", part, SystemPhase.Publish, "a:one")]);

        Assert.Multiple(() =>
        {
            // The engine's phase runs before Publish, so the step runs before the module's system.
            Assert.That(ScheduledIds(world), Is.EqualTo(new[] { TallyPart.Step, "a:one" }));
            Assert.That(world.GetPhase(0), Is.EqualTo(SystemPhase.ApplyStructuralChanges));
        });
    }

    [Test]
    public void Build_WithAPartThatReportsALoadError_FailsNamingTheModuleThatAddedIt()
    {
        using var host = new WorldHost();
        var part = new TallyPart();
        part.Declare(new NamespacedId("a:absent"));
        var builder = host.Builder([new TallyModule("a:tally", part, SystemPhase.Update, "a:one")]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.Multiple(() =>
        {
            Assert.That(error.Message, Does.Contain("a:tally").And.Contain("a:absent"));
            Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
        });
    }

    private static IEnumerable<string> ScheduledIds(World world) =>
        Enumerable.Range(0, world.SystemCount).Select(order => world.GetSystem(order).ToString());
}
