// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Core;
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

    // The bug this catches: a registry that hands the host its own answer rather than the module's, so a mod
    // registers a command the game answers for it.
    [Test]
    public void RunsOfAConsoleCommand_OfAModulesOwnCommand_AnswersWhatThatModuleSays()
    {
        using var host = new WorldHost();
        var world = host.Build([new KeptRowsModule()]);

        Assert.That(
            TheAnswerOf(world, KeptRowsModule.HowMany, """{"row":1}"""),
            Is.EqualTo(KeptRowsModule.InTheSecondRow.ToString(CultureInfo.InvariantCulture)));
    }

    // A refused command leaves the world exactly as it stood: nothing it does reaches a store, so the state a
    // save or a peer would compare is the state it was asked over.
    [Test]
    public void RunsOfAConsoleCommand_WithAnArgumentTheModuleRefuses_GivesItsReasonAndLeavesTheWorldAsItStood()
    {
        using var host = new WorldHost();
        var world = host.Build([new KeptRowsModule()]);
        var before = world.StateHashNow();

        Assert.Multiple(() =>
        {
            Assert.That(
                () => TheAnswerOf(world, KeptRowsModule.HowMany, """{"row":2}"""),
                Throws.InvalidOperationException.With.Message.Contains("2 is no row of the store"));
            Assert.That(world.StateHashNow(), Is.EqualTo(before));
        });
    }

    // The engine's one mutation path, as a mod meets it: a console command answers the world, and a write
    // from one is refused by the same check that refuses any write outside a system's own run (design
    // principle 5).
    [Test]
    public void RunsOfAConsoleCommand_ThatWritesAStore_IsRefusedBecauseNoSystemIsRunning()
    {
        using var host = new WorldHost();
        var world = host.Build([new WritingConsoleModule()]);

        Assert.That(
            () => TheAnswerOf(world, WritingConsoleModule.Spend, "{}"),
            Throws.TypeOf<StoreAccessException>().With.Message.Contains(WritingConsoleModule.Purse));
    }

    // What the world's one console command writes for this request, as a console and a control client get it.
    private static string TheAnswerOf(World world, string name, string arguments)
    {
        var command = world.GetConsoleCommand(0);
        Assert.That(command.Declares.Name, Is.EqualTo(name));
        var answer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(answer);
        command.Runs(new ControlRequest(name, default, Encoding.UTF8.GetBytes(arguments)), writer);
        writer.Flush();
        return Encoding.UTF8.GetString(answer.WrittenSpan);
    }
}
