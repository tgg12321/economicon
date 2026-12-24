// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a module registers as a console command, and what a host reads back: the one list a console shows
/// and a control client is given (work/m5-devtools-console/goal.md, <i>One registry</i>). The list is in
/// ordinal name order whatever order the modules registered in, so what a host prints never depends on the
/// order it handed the modules in.
/// </summary>
public class WorldConsoleCommandTests
{
    [Test]
    public void GetConsoleCommand_OfAWorldsConsoleCommands_ListsEachWithItsNameMeaningAndArguments()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        var crates = world.GetConsoleCommand(0).Declares;
        var lanes = world.GetConsoleCommand(1).Declares;

        Assert.Multiple(() =>
        {
            Assert.That(world.ConsoleCommandCount, Is.EqualTo(2));
            Assert.That(crates.Name, Is.EqualTo(ConsoleModule.Crates));
            Assert.That(crates.Means, Is.EqualTo(ConsoleModule.CratesMeans));
            Assert.That(crates.Takes, Is.EqualTo(new[] { ConsoleModule.Lane, ConsoleModule.Since }));
            Assert.That(lanes.Name, Is.EqualTo(ConsoleModule.Lanes));
            Assert.That(lanes.Means, Is.EqualTo(ConsoleModule.LanesMeans));
            Assert.That(lanes.Takes, Is.Empty);
        });
    }

    /// <summary>
    /// The list is in the commands' own name order, not in the order the modules registered them: the claim
    /// module's ID sorts after the console module's, so it registers second, yet its command's name sorts
    /// first and comes first in the list.
    /// </summary>
    [Test]
    public void GetConsoleCommand_OfCommandsTwoModulesRegistered_ListsThemInTheirOwnNameOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule(), new ConsoleClaimModule()]);

        var names = new string[world.ConsoleCommandCount];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = world.GetConsoleCommand(i).Declares.Name;
        }

        Assert.That(names, Is.EqualTo(new[] { ConsoleClaimModule.Claimed, ConsoleModule.Crates, ConsoleModule.Lanes }));
    }

    /// <summary>
    /// Two modules claiming one console command fail the world's load, naming both: a console that ran
    /// whichever of them registered first would run a different command in two hosts that handed the same
    /// modules in in a different order.
    /// </summary>
    [Test]
    public void Build_WithTwoModulesRegisteringOneConsoleCommandName_FailsTheLoadNamingBoth()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new ConsoleModule(), new ConsoleClaimModule(ConsoleModule.Crates)]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            error!.Message,
            Does.Contain(ConsoleModule.Crates).And.Contain("a:console").And.Contain("c:console-claim"));
    }

    [Test]
    public void Build_WithOneModuleRegisteringOneNameTwice_FailsTheLoadNamingTheModule()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new ConsoleModule(ConsoleModule.Lanes)]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(error!.Message, Does.Contain(ConsoleModule.Lanes).And.Contain("a:console"));
    }

    [Test]
    public void GetConsoleCommand_OfAnIndexTheWorldHasNoCommandAt_Refuses()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetConsoleCommand(world.ConsoleCommandCount));
    }
}
