// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The entity count the <c>core-load</c> equality proofs run at, and the one place it comes from: the
/// environment variable the CI workflow sets, with the scenario's own size wherever it is unset.
/// </summary>
[NonParallelizable] // One test sets the variable in this process.
public class CoreLoadSizeTests
{
    [TestCase(null)]
    [TestCase("")]
    public void LoadOf_WithNothingNamingASize_IsTheScenariosOwnShape(string? unset)
    {
        var load = CoreLoadSize.LoadOf(unset);

        Assert.Multiple(() =>
        {
            Assert.That(load.Entities, Is.EqualTo(CoreLoadModule.ScenarioEntities));
            Assert.That(load.ChurnPerTick, Is.EqualTo(CoreLoadModule.ScenarioChurnPerTick));
            Assert.That(load.FieldRows, Is.EqualTo(CoreLoadModule.ScenarioFieldRows));
        });
    }

    [Test]
    public void LoadOf_WithAnEntityCountNamed_IsALoadOfThatManyEntitiesChurningTheScenariosOwn()
    {
        var load = CoreLoadSize.LoadOf("20000");

        Assert.Multiple(() =>
        {
            Assert.That(load.Entities, Is.EqualTo(20_000));
            Assert.That(load.ChurnPerTick, Is.EqualTo(CoreLoadModule.ScenarioChurnPerTick));
            Assert.That(load.FieldRows, Is.EqualTo(CoreLoadSize.HostedFieldRows));
        });
    }

    // The floor the goal sets on a hosted size: the smallest world the design's range holds. A runner that
    // named fewer would be proving equality over a world smaller than any the engine is built for.
    [Test]
    public void LoadOf_WithFewerEntitiesThanTheSmallestWorld_SaysSoAndNamesTheVariable()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => CoreLoadSize.LoadOf("9000"));

        Assert.That(
            refused.Message,
            Does.Contain(CoreLoadSize.Variable).And.Contain("9000").And.Contain("10000"));
    }

    [Test]
    public void LoadOf_WithAValueThatIsNoCount_SaysSoAndNamesTheVariable()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => CoreLoadSize.LoadOf("ten thousand"));

        Assert.That(refused.Message, Does.Contain(CoreLoadSize.Variable).And.Contain("ten thousand"));
    }

    [Test]
    public void TheWorldsLoad_WithTheVariableSet_IsALoadOfTheEntitiesItNames()
    {
        var before = Environment.GetEnvironmentVariable(CoreLoadSize.Variable);
        try
        {
            Environment.SetEnvironmentVariable(CoreLoadSize.Variable, "30000");

            Assert.That(CoreLoadSize.TheWorldsLoad().Entities, Is.EqualTo(30_000));
        }
        finally
        {
            Environment.SetEnvironmentVariable(CoreLoadSize.Variable, before);
        }
    }
}
