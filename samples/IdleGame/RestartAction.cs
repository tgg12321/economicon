// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// Starting the run over: everything a run built up goes, and the restart the player took is counted, which
/// is what leaves its bonus laid over every run after it. Refused until the run has earned what the restart
/// asks for, so a player, a mod and a bot are all held to the same threshold.
/// </summary>
internal sealed class RestartAction(
    Restarts restarts,
    Workshops workshops,
    Upgrades upgrades,
    TableStore stock,
    TableStore coins,
    TableStore sales) : IAction<Purchase>
{
    private readonly ActionVerdict _noSuchRestart = ActionVerdict.RejectedBecause(IdleModule.NoSuchRestart);
    private readonly ActionVerdict _tooLittleEarned = ActionVerdict.RejectedBecause(IdleModule.TooLittleEarned);

    public ActionVerdict Validate(in SystemContext context, in Purchase input)
    {
        if (input.Row < 0 || input.Row >= restarts.Count)
        {
            return _noSuchRestart;
        }

        return Earned() >= restarts.Threshold(input.Row) ? ActionVerdict.Accepted : _tooLittleEarned;
    }

    public void Apply(in SystemContext context, in Purchase input)
    {
        stock.Write<long>(IdleModule.StockCount).Clear();
        stock.Write<long>(IdleModule.StockMade).Clear();
        stock.Write<long>(IdleModule.StockUsed).Clear();
        coins.Write<long>(IdleModule.CoinCount).Clear();
        coins.Write<long>(IdleModule.CoinsSpent).Clear();
        sales.Write<long>(IdleModule.SoldCount).Clear();
        sales.Write<long>(IdleModule.EarnedCoins).Clear();
        upgrades.Forget();
        workshops.Restart(in context);
        restarts.Take(in context, input.Row);
    }

    // What this run has earned, over every good it sold. The threshold is read against the run being started
    // over and not against everything the player has ever earned, which a restart clears along with the rest
    // of the run: earnings that outlived a restart would leave every later threshold met before it began.
    private long Earned()
    {
        var earned = sales.Read<long>(IdleModule.EarnedCoins);
        var run = 0L;
        foreach (var good in earned)
        {
            run = DMath.Add(run, good);
        }

        return run;
    }
}
