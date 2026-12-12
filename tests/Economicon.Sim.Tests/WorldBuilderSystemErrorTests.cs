// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldBuilderSystemErrorTests
{
    private static readonly string[] EarlyThenLate = [ScheduleFixture.CommandStep, "a:early", "a:late"];

    [Test]
    public void Build_WithAModulesSystemInTheEnginesPhase_FailsNamingTheSystemAndItsModule()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
            [ScheduleFixture.System("a:one", SystemPhase.ApplyStructuralChanges)])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:one'").And.Contain("'a:mod'")
            .And.Contain(nameof(SystemPhase.ApplyStructuralChanges)));
    }

    [Test]
    public void Build_WithACycleOfConstraints_FailsListingTheCycleInOrder()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("a:one", SystemPhase.Update, after: ["a:three"]),
            ScheduleFixture.System("a:two", SystemPhase.Update, after: ["a:one"]),
            ScheduleFixture.System("a:three", SystemPhase.Update, after: ["a:two"]),
        ])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain(
            "'a:one' of module 'a:mod' runs after 'a:three' of module 'a:mod' runs after 'a:two' of module "
            + "'a:mod' runs after 'a:one' of module 'a:mod'"));
    }

    [Test]
    public void Build_WithACycleOfBeforeConstraints_Fails()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("a:one", SystemPhase.Update, before: ["a:two"]),
            ScheduleFixture.System("a:two", SystemPhase.Update, before: ["a:one"]),
        ])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:one'").And.Contain("'a:two'").And.Contain("cycle"));
    }

    [Test]
    public void Build_WithASystemConstrainedAgainstItself_Fails()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
            [ScheduleFixture.System("a:one", SystemPhase.Update, after: ["a:one"])])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:one'").And.Contain("cycle"));
    }

    [Test]
    public void Build_WithTwoSystemsOfTheSameId_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new SystemsModule("a:one", [ScheduleFixture.System("a:same", SystemPhase.Update)]),
            new SystemsModule("a:two", [ScheduleFixture.System("a:same", SystemPhase.Publish)]),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:same'").And.Contain("'a:one'").And.Contain("'a:two'"));
    }

    [Test]
    public void Build_WithAConstraintNamingASystemNoModuleRegistered_FailsNamingBothSystemsAndTheModule()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
            [ScheduleFixture.System("a:one", SystemPhase.Update, after: ["a:absent"])])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:one'").And.Contain("'a:mod'").And.Contain("'a:absent'"));
    }

    [Test]
    public void Build_WithABeforeConstraintNamingASystemNoModuleRegistered_Fails()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
            [ScheduleFixture.System("a:one", SystemPhase.Update, before: ["a:absent"])])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:one'").And.Contain("'a:absent'"));
    }

    [Test]
    public void Build_WithAnAfterConstraintThePhaseOrderContradicts_FailsNamingBothSystemsAndPhases()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("a:early", SystemPhase.PreUpdate, after: ["a:late"]),
            ScheduleFixture.System("a:late", SystemPhase.Publish),
        ])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:early'").And.Contain("'a:late'").And.Contain("'a:mod'")
            .And.Contain(nameof(SystemPhase.PreUpdate)).And.Contain(nameof(SystemPhase.Publish)));
    }

    [Test]
    public void Build_WithABeforeConstraintThePhaseOrderContradicts_Fails()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("a:late", SystemPhase.Publish, before: ["a:early"]),
            ScheduleFixture.System("a:early", SystemPhase.PreUpdate),
        ])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:late'").And.Contain("'a:early'"));
    }

    [Test]
    public void Build_WithAConstraintThePhaseOrderAlreadySatisfies_BuildsTheWorld()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new SystemsModule("a:mod",
        [
            ScheduleFixture.System("a:late", SystemPhase.Publish, after: ["a:early"]),
            ScheduleFixture.System("a:early", SystemPhase.PreUpdate, before: ["a:late"]),
        ])]);

        var world = builder.Build();

        Assert.That(ScheduledIds(world), Is.EqualTo(EarlyThenLate));
    }

    [Test]
    public void AddSystem_WithNoDeclaration_FailsNamingTheModule()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new NullAddingModule()]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:mod'"));
    }

    [Test]
    public void SystemDeclaration_WithNoSystem_Throws() =>
        Assert.Throws<ArgumentNullException>(() =>
            new SystemDeclaration(new NamespacedId("a:one"), SystemPhase.Update, null!));

    private static IEnumerable<string> ScheduledIds(World world) =>
        Enumerable.Range(0, world.SystemCount).Select(order => world.GetSystem(order).ToString());

    private sealed class NullAddingModule : IModule
    {
        public NamespacedId Id { get; } = new("a:mod");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) => builder.AddSystem(null!);
    }
}
