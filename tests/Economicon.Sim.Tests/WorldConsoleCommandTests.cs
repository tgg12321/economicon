// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a module registers as a console command, and what a host asking for one gets back (design section
/// 4.6: a module registers console commands, and section 9: the console and the CLI share one registry). A
/// console command answers the world as it stands between ticks; it never changes it, which the world's own
/// store access check holds it to.
/// </summary>
public class WorldConsoleCommandTests
{
    private const string NoSuchRow = "2";

    [Test]
    public void GetConsoleCommand_OfAWorldsConsoleCommands_ListsEachWithItsIdAndWhatItMeans()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        var listed = new RegisteredConsoleCommand[world.ConsoleCommandCount];
        for (var order = 0; order < listed.Length; order++)
        {
            listed[order] = world.GetConsoleCommand(order);
        }

        Assert.That(listed, Is.EqualTo(new[]
        {
            new RegisteredConsoleCommand(new NamespacedId(ConsoleModule.HowMany), ConsoleModule.Means),
        }));
    }

    // The bug this catches: a registry that hands the host its own answer rather than the module's, so a mod
    // registers a command the game answers for it.
    [Test]
    public void RunConsoleCommand_OfAModulesOwnCommand_AnswersWhatThatModuleSays()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        var answer = world.RunConsoleCommand(new NamespacedId(ConsoleModule.HowMany), "1");

        Assert.That(answer, Is.EqualTo(ConsoleAnswer.Says($"row 1 keeps {ConsoleModule.InTheSecondRow}")));
    }

    // The bug this catches: a refusal from a module read as an answer, so a host prints what the module meant
    // as a reason and a caller cannot tell a refused command from an answered one.
    [Test]
    public void RunConsoleCommand_WithAnArgumentTheModuleRefuses_AnswersTheRefusalWithItsReason()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        var answer = world.RunConsoleCommand(new NamespacedId(ConsoleModule.HowMany), NoSuchRow);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Refused, Is.True);
            Assert.That(answer.Text, Does.Contain(NoSuchRow));
        });
    }

    // A refused command leaves the world exactly as it stood: nothing it does reaches a store, so the state
    // a save or a peer would compare is the state it was asked over.
    [Test]
    public void RunConsoleCommand_WithAnArgumentTheModuleRefuses_LeavesTheWorldAsItStood()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);
        var before = world.StateHashNow();

        world.RunConsoleCommand(new NamespacedId(ConsoleModule.HowMany), NoSuchRow);

        Assert.That(world.StateHashNow(), Is.EqualTo(before));
    }

    [Test]
    public void RunConsoleCommand_OfACommandNoModuleRegistered_IsRefusedByTheWorld()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        Assert.That(
            () => world.RunConsoleCommand(new NamespacedId("b:whatever"), string.Empty),
            Throws.ArgumentException.With.Message.Contains("b:whatever"));
    }

    // The bug this catches: two mods, each with a command of the same name, loading quietly so that which one
    // answers depends on the load order - the mistake Factorio's remote.add_interface refuses outright
    // (lua-api.factorio.com/latest/classes/LuaRemote.html).
    [Test]
    public void Build_WithTwoModulesRegisteringOneConsoleCommandId_FailsTheLoadNamingIt()
    {
        using var host = new WorldHost();

        Assert.That(
            () => host.Build([new ConsoleModule(), new TwinConsoleModule()]),
            Throws.TypeOf<WorldLoadException>().With.Message.Contains(ConsoleModule.HowMany));
    }

    // The engine's one mutation path, as a mod meets it: a console command answers the world, and a write
    // from one is refused by the same check that refuses any write outside a system's own run (design
    // principle 5).
    [Test]
    public void RunConsoleCommand_OfACommandThatWritesAStore_IsRefusedBecauseNoSystemIsRunning()
    {
        using var host = new WorldHost();
        var world = host.Build([new WritingConsoleModule()]);

        Assert.That(
            () => world.RunConsoleCommand(new NamespacedId(WritingConsoleModule.Spend), "1"),
            Throws.TypeOf<StoreAccessException>().With.Message.Contains(WritingConsoleModule.Purse));
    }
}
