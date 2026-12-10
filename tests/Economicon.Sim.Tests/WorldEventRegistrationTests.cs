// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A sim event type is a part of a pack like any other: one module registers it under its own
/// <c>pack:name</c>, every other module reaches it by that ID, and a world whose modules disagree about a
/// type is never built.
/// </summary>
public class WorldEventRegistrationTests
{
    private const string Publish = "a:publish";

    [Test]
    public void Build_WithTwoModulesRegisteringOneEventTypeId_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new SignalsModule("a:mint", Publisher("a:mint-publish")),
            new SignalsModule("a:bank", Publisher("a:bank-publish")),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("event type").And.Contain($"'{SignalsModule.Posted}'")
            .And.Contain("'a:bank'").And.Contain("'a:mint'"));
    }

    /// <summary>
    /// The engine registers its rejection type for every world, before any module names anything: a pack
    /// that tries to take that ID over fails the load as any second registration does, naming the engine's
    /// own module. A mod that could register it would decide what every refusal of the world looks like.
    /// </summary>
    [Test]
    public void Build_WithAModuleRegisteringTheEnginesRejectionType_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new RegisteringModule(
                "b:rejections",
                builder => builder.AddEventType<CommandRejected>(new NamespacedId(CommandRejections.EventType))),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            failure.Message,
            Does.Contain($"'{CommandRejections.EventType}'").And.Contain("'b:rejections'")
                .And.Contain("'engine:commands'"));
    }

    // Nothing would ever publish it, so a module reading it is reading a type its world does not have. Said
    // at the load, where a bad set of packs belongs, and not as an empty read every tick.
    [Test]
    public void Build_WithAnEventTypeNoModuleRegistered_FailsNamingTheTypeAndTheModuleThatReadsIt()
    {
        using var host = new WorldHost();
        var seen = new List<Signal>();
        var builder = host.Builder(
            [new SignalsModule("a:reader", posted => [Signals.Reader("a:read", posted, seen)], registers: false)]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain($"'{SignalsModule.Posted}'").And.Contain("'a:reader'")
            .And.Contain("no module registered"));
    }

    [Test]
    public void Build_WithAModuleNamingAnEventTypeWithAnotherPayload_FailsNamingTheTypeAndThePayload()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new SignalsModule("a:signals", Publisher(Publish)),
            new RegisteringModule(
                "b:reader", builder => builder.GetEventType<Posting>(new NamespacedId(SignalsModule.Posted))),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain($"'{SignalsModule.Posted}'").And.Contain("'b:reader'")
            .And.Contain(typeof(Posting).ToString()));
    }

    // A pack publishes into a type another pack registered, knowing nothing but its ID and its payload, and
    // the two may register in either order.
    [Test]
    public void Build_WithAModuleNamingATypeAnotherModuleRegisters_GivesBothTheSameEventType()
    {
        using var host = new WorldHost();
        var registers = new SignalsModule("a:signals", Publisher(Publish));
        var names = new SignalsModule("b:reader", Publisher("b:publish"), registers: false);

        host.Build([names, registers]);

        Assert.That(names.Made, Is.SameAs(registers.Made));
    }

    private static Func<WorldEvent<Signal>, SystemDeclaration[]> Publisher(string id) =>
        posted => [Signals.Publisher(id, posted, [new Signal(1, 10)])];
}
