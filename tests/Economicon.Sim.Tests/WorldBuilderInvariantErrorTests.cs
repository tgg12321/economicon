// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldBuilderInvariantErrorTests
{
    [Test]
    public void Build_WithTwoModulesSharingAnInvariantId_FailsNamingTheIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(SharingAnId(reversed: false));

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure!.Message, Does.Contain("'core:money'").And.Contain("'a:mod'").And.Contain("'b:other'"));
    }

    [Test]
    public void Build_WithTwoModulesSharingAnInvariantId_SaysTheSameWhicheverRegisteredFirst()
    {
        using var firstHost = new WorldHost();
        using var secondHost = new WorldHost();
        var asGiven = Assert.Throws<WorldLoadException>(() => firstHost.Builder(SharingAnId(reversed: false)).Build());
        var reversed = Assert.Throws<WorldLoadException>(() => secondHost.Builder(SharingAnId(reversed: true)).Build());

        Assert.That(reversed!.Message, Is.EqualTo(asGiven!.Message));
    }

    [Test]
    public void Build_WithOneModuleRegisteringAnInvariantIdTwice_FailsNamingThatModule()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new InvariantsModule(
            "a:mod",
            [InvariantsModule.Invariant("core:money"), InvariantsModule.Invariant("core:money")])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure!.Message, Does.Contain("'core:money'").And.Contain("'a:mod'"));
    }

    [Test]
    public void Build_WithANegativeCheckInterval_FailsNamingTheInterval()
    {
        using var host = new WorldHost(checkInterval: -3);
        var builder = host.Builder([new InvariantsModule("a:mod", [InvariantsModule.Invariant("core:money")])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure!.Message, Does.Contain("-3"));
    }

    private static IReadOnlyList<IModule> SharingAnId(bool reversed)
    {
        var mod = new InvariantsModule("a:mod", [InvariantsModule.Invariant("core:money")]);
        var other = new InvariantsModule("b:other", [InvariantsModule.Invariant("core:money")]);
        return reversed ? [other, mod] : [mod, other];
    }
}
