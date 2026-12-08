// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class WorldSeedTests
{
    // Whoever built the world chose the number; the world has to be able to say which one, or a player who
    // wants the same world again has nothing to type in.
    [TestCase(0UL)]
    [TestCase(99UL)]
    [TestCase(ulong.MaxValue)]
    public void Value_OfASeed_IsTheNumberItWasMadeFrom(ulong number)
    {
        Assert.That(new WorldSeed(number).Value, Is.EqualTo(number));
    }

    // A world nobody seeded is seeded 0, which is a seed like any other: its draws are the same everywhere.
    [Test]
    public void Value_OfTheDefaultSeed_IsZero()
    {
        Assert.That(((WorldSeed)default).Value, Is.Zero);
    }
}
