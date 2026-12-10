// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldBuilderModuleErrorTests
{
    [Test]
    public void Build_WithADependencyNoModuleProvides_FailsNamingBothModuleIds()
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();
        var builder = host.Builder([new RecordingModule("a:needs", registered, "a:absent")]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(error.Message, Does.Contain("a:needs").And.Contain("a:absent"));
    }

    [Test]
    public void Build_WithADependencyCycle_FailsListingTheCycleInOrder()
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();
        var builder = host.Builder(
        [
            new RecordingModule("a:one", registered, "a:three"),
            new RecordingModule("a:two", registered, "a:one"),
            new RecordingModule("a:three", registered, "a:two"),
        ]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            error.Message,
            Does.Contain("'a:one' depends on 'a:three' depends on 'a:two' depends on 'a:one'"));
    }

    [Test]
    public void Build_WithTwoModulesOfTheSameId_FailsNamingThatId()
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();
        var builder = host.Builder(
            [new RecordingModule("a:same", registered), new RecordingModule("a:same", registered)]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(error.Message, Does.Contain("a:same"));
    }

    [Test]
    public void Build_WhenAModulesRegisterThrows_FailsNamingThatModuleAndKeepsTheCause()
    {
        using var host = new WorldHost();
        var cause = new InvalidOperationException("the workshop has no bench");
        var builder = host.Builder([new ThrowingModule("a:breaks", cause)]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        // The cause's own words go in the message too: a host or an agent reading one log line should not
        // have to walk the inner exception to learn what the module complained about.
        Assert.That(error.Message, Does.Contain("a:breaks").And.Contain("the workshop has no bench"));
        Assert.That(error.InnerException, Is.SameAs(cause));
    }

    [Test]
    public void Build_WhenAModuleIsMissingItsDependency_RegistersNoModule()
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();
        var builder = host.Builder(
            [new RecordingModule("a:needs", registered, "a:absent"), new RecordingModule("a:other", registered)]);

        Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(registered, Is.Empty);
    }

    // A module list comes from a host or a mod loader, so a hole in it is a load error that says where, not a
    // null reference thrown somewhere inside the build.
    [Test]
    public void Build_WithANullModuleInTheList_FailsSayingWhereItIs()
    {
        using var host = new WorldHost();
        var registered = new List<NamespacedId>();
        var builder = host.Builder([new RecordingModule("a:real", registered), null!]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(error.Message, Does.Contain("1"));
    }

    [Test]
    public void WorldBuilder_WithNoModuleListAtAll_Throws()
    {
        using var host = new WorldHost();
        Assert.Throws<ArgumentNullException>(() => host.Builder(null!));
    }

    private sealed class ThrowingModule(string id, Exception cause) : IModule
    {
        public NamespacedId Id { get; } = new(id);

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) => throw cause;
    }
}
