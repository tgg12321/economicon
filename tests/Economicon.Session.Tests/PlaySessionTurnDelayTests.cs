// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The turn delay: a command submitted after tick T targets tick T + k, and the tick that applies it is the
/// one whose turn carries it (design section 8). Over loopback a one-player session uses k = 1, so a command
/// applies on the next tick.
/// </summary>
public class PlaySessionTurnDelayTests
{
    private const int TicksRunFirst = 11;
    private const int LastTickRunFirst = TicksRunFirst - 1;
    private const int Row = 1;
    private const long Amount = 7;

    [TestCase(1, LastTickRunFirst + 1)]
    [TestCase(2, LastTickRunFirst + 2)]
    public void Submit_AfterATickHasRun_HasTheCommandAppliedTheTurnDelayAhead(int turnDelay, long appliedInTick)
    {
        using var host = new WorldHost();
        var orders = new OrdersModule();
        var world = host.Build(orders);
        var session = Plays.Loopback(world, turnDelay: turnDelay);
        Plays.Run(session, TicksRunFirst);

        Plays.Post(session, slot: 0, Row, Amount);
        Plays.Run(session, turnDelay + 1);

        Assert.Multiple(() =>
        {
            Assert.That(orders.Amount[Row], Is.EqualTo(Amount), "the amount the command posted");
            Assert.That(orders.Ticks[Row], Is.EqualTo(appliedInTick), "the tick the command applied in");
        });
    }
}
