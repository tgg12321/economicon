// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Collecting a failed rule costs a tick nothing: a world whose effect divides by zero on most of its rows
/// every tick allocates no bytes once it is warm, whether the failure is the first the world has seen, one
/// it is already holding, or one there is no room for.
/// </summary>
[NonParallelizable]
public class RuleFailureAllocationTests
{
    private const int WarmUpRuns = 100;

    private const int MeasuredRuns = 1_000;

    [Test]
    public void Advance_OfAWorldWhoseEffectFailsEveryTickAfterWarmUp_AllocatesNothing()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails);
        var world = host.Build();

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);
    }

    // A world with no room left counts the failure it dropped, which must cost no more than holding one.
    [Test]
    public void Advance_OfAWorldWithNoRoomToHoldAFailureAfterWarmUp_AllocatesNothing()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails, failureCapacity: 0);
        var world = host.Build();

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);
    }
}
