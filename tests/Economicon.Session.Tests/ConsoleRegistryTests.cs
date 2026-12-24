// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The one list of what may be run against a run: the control API methods the host answers and the console
/// commands the world's modules registered, together (work/m5-devtools-console/goal.md, <i>One registry</i>).
/// A console and a control client are told about them out of this one list, so neither can offer what the
/// other does not.
/// </summary>
public class ConsoleRegistryTests
{
    private static readonly ConsoleEntry Step = new("world:step", [], "Runs one tick.");

    private static readonly ConsoleEntry Stop = new("host:stop", [], "Ends the run.");

    [Test]
    public void Entries_OfAHostsMethodsAndAWorldsConsoleCommands_HoldsThemTogetherInNameOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        var registry = new ConsoleRegistry([Step, Stop], world);

        Assert.That(
            registry.Entries.Select(entry => entry.Name),
            Is.EqualTo(new[] { Stop.Name, ConsoleModule.Crates, Step.Name }));
    }

    /// <summary>
    /// A module's console command keeps the help and the arguments it was registered with: the registry
    /// lists it as the module declared it, so a console and a client say the same of it.
    /// </summary>
    [Test]
    public void Entries_OfAWorldsConsoleCommand_HoldsTheMeaningAndArgumentsItsModuleRegistered()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        var registry = new ConsoleRegistry([Step], world);

        var crates = registry.Entries.Single(
            entry => string.Equals(entry.Name, ConsoleModule.Crates, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(crates.Means, Is.EqualTo(ConsoleModule.Means));
            Assert.That(crates.Takes, Is.EqualTo(new[] { ConsoleModule.Lane }));
        });
    }

    [Test]
    public void Entries_OfAWorldWhoseModulesRegisteredNoConsoleCommand_AreTheHostsMethodsAlone()
    {
        using var host = new WorldHost();
        var world = host.Build([new OrdersModule()]);

        var registry = new ConsoleRegistry([Step, Stop], world);

        Assert.That(registry.Entries.Select(entry => entry.Name), Is.EqualTo(new[] { Stop.Name, Step.Name }));
    }

    /// <summary>
    /// A console command of a module that is named like a method the host already answers is refused where
    /// the two lists meet: a console or a client running that name would otherwise reach whichever of them
    /// the registry happened to hold first.
    /// </summary>
    [Test]
    public void ConsoleRegistry_OfAWorldCommandNamedLikeAControlApiMethod_RefusesNamingIt()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule(command: "world:step")]);

        var error = Assert.Throws<ArgumentException>(() => new ConsoleRegistry([Step, Stop], world));

        Assert.That(error!.Message, Does.Contain("world:step"));
    }
}
