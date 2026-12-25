// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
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
    private static readonly string[] TheWorldNamesSharingAPrefix = ["world:step", "world:stop"];

    private static readonly RunnableEntry Step = new(
        new ConsoleEntry("world:step", [], "Runs one tick."), (in ControlRequest _, Utf8JsonWriter result) =>
            result.WriteStringValue("stepped"));

    private static readonly RunnableEntry Stop = new(
        new ConsoleEntry("host:stop", [], "Ends the run."), (in ControlRequest _, Utf8JsonWriter result) =>
            result.WriteStringValue("stopped"));

    [Test]
    public void Entries_OfAHostsMethodsAndAWorldsConsoleCommands_HoldsThemTogetherInNameOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule()]);

        var registry = new ConsoleRegistry([Step, Stop], world);

        Assert.That(
            registry.Entries.Select(entry => entry.Name),
            Is.EqualTo(new[] { Stop.Declares.Name, ConsoleModule.Crates, Step.Declares.Name }));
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

        Assert.That(registry.Entries.Select(entry => entry.Name), Is.EqualTo(new[] { Stop.Declares.Name, Step.Declares.Name }));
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

    /// <summary>
    /// Running an entry of the host's own control API reaches the method the host handed in, with the
    /// arguments the request carries: the registry is what a console runs a line through, and it runs the
    /// host's methods unchanged (work/m5-devtools-console/goal.md, <i>One registry</i>).
    /// </summary>
    [Test]
    public void Runs_AnEntryOfTheHostsOwnMethods_ReachesTheMethodTheHostHandedIn()
    {
        using var host = new WorldHost();
        var registry = new ConsoleRegistry([Step, Stop], host.Build([new ConsoleModule()]));

        var answer = Answered(registry, "host:stop");

        Assert.That(answer, Is.EqualTo("\"stopped\""));
    }

    /// <summary>
    /// And running a module's own console command reaches what that module registered, with the argument the
    /// request carries: no file of the engine names the mod, and a control client reaches it the same way.
    /// </summary>
    [Test]
    public void Runs_AnEntryOfAWorldsConsoleCommand_ReachesWhatTheModuleRegistered()
    {
        using var host = new WorldHost();
        var registry = new ConsoleRegistry([Step], host.Build([new ConsoleModule()]));

        var answer = Answered(registry, ConsoleModule.Crates, """{"lane":2}""");

        Assert.That(answer, Is.EqualTo("""{"lane":2,"crates":0}"""));
    }

    [Test]
    public void IndexOf_ANameNoEntryOfTheRegistryHolds_IsNoEntry()
    {
        using var host = new WorldHost();
        var registry = new ConsoleRegistry([Step, Stop], host.Build([new ConsoleModule()]));

        Assert.Multiple(() =>
        {
            Assert.That(registry.IndexOf("world:stepp"), Is.EqualTo(ConsoleRegistry.NoEntry));
            Assert.That(registry.IndexOf("world:ste"), Is.EqualTo(ConsoleRegistry.NoEntry));
            Assert.That(registry.IndexOf(""), Is.EqualTo(ConsoleRegistry.NoEntry));
            Assert.That(registry.Entries[registry.IndexOf("world:step")].Name, Is.EqualTo("world:step"));
        });
    }

    /// <summary>
    /// What a console completes a half-typed name with: every entry whose name starts with what was typed, in
    /// the one order the registry lists them in, whichever side each came from.
    /// </summary>
    [Test]
    public void NamesStartingWith_APrefixTwoEntriesShare_AreBothOfThemInTheRegistrysOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new ConsoleModule(command: "world:stop")]);
        var registry = new ConsoleRegistry([Step, Stop], world);

        var found = registry.NamesStartingWith("world:st");

        Assert.That(
            registry.Entries.Take(found).Select(entry => entry.Name),
            Is.EqualTo(TheWorldNamesSharingAPrefix));
    }

    [Test]
    public void NamesStartingWith_APrefixNoEntryStartsWith_AreNone()
    {
        using var host = new WorldHost();
        var registry = new ConsoleRegistry([Step, Stop], host.Build([new ConsoleModule()]));

        Assert.That(registry.Entries.Take(registry.NamesStartingWith("zz")), Is.Empty);
    }

    // What one entry of the registry answers, as the JSON a control response and a typed line both carry.
    private static string Answered(ConsoleRegistry registry, string name, string arguments = "{}")
    {
        var stream = new MemoryStream();
        using (var answer = new Utf8JsonWriter(stream))
        {
            registry.Runs(registry.IndexOf(name))(
                new ControlRequest(name, default, Encoding.UTF8.GetBytes(arguments)), answer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
