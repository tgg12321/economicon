// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What a benchmark scenario hands its report for one system of the world it ran. A scenario is a mod's code
/// or a game's, so what it hands over is checked where it arrives: a missing part of it says so here rather
/// than somewhere in the report later.
/// </summary>
public class ScenarioSystemTimesTests
{
    private static readonly long[] TwoTicks = [100, 300];

    [Test]
    public void Constructor_AnIdAPhaseAndTimes_KeepsTheTimesItWasHanded()
    {
        var system = new ScenarioSystemTimes("market:clear", "Update", TwoTicks);

        Assert.That(system.Id, Is.EqualTo("market:clear"));
        Assert.That(system.Phase, Is.EqualTo("Update"));
        Assert.That(system.Timestamps.ToArray(), Is.EqualTo(TwoTicks));
    }

    [TestCase(null, "Update", "id")]
    [TestCase("market:clear", null, "phase")]
    public void Constructor_WithoutOneOfItsParts_ThrowsNamingThatPart(string? id, string? phase, string part)
    {
        Assert.That(
            () => new ScenarioSystemTimes(id!, phase!, TwoTicks),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo(part));
    }

    [Test]
    public void Constructor_WithNoTimes_ThrowsNamingThem()
    {
        Assert.That(
            () => new ScenarioSystemTimes("market:clear", "Update", null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("timestamps"));
    }
}
