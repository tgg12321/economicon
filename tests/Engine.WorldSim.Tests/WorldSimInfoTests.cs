// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using TradeGame.Engine.WorldSim;

namespace TradeGame.Engine.WorldSim.Tests;

public class WorldSimInfoTests
{
    [Test]
    public void Description_IsSet() => Assert.That(WorldSimInfo.Description, Is.Not.Empty);
}
