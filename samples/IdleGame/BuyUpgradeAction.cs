// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// Buying an upgrade: the coins it asks for, once, and the numbers it changes for the rest of the run. An
/// upgrade already owned is refused rather than charged again.
/// </summary>
internal sealed class BuyUpgradeAction(Upgrades upgrades, TableStore coins) : IAction<Purchase>
{
    private readonly ActionVerdict _noSuchUpgrade = ActionVerdict.RejectedBecause(IdleModule.NoSuchUpgrade);
    private readonly ActionVerdict _alreadyUpgraded = ActionVerdict.RejectedBecause(IdleModule.AlreadyUpgraded);
    private readonly ActionVerdict _tooFewCoins = ActionVerdict.RejectedBecause(IdleModule.TooFewCoins);

    public ActionVerdict Validate(in SystemContext context, in Purchase input)
    {
        if (input.Row < 0 || input.Row >= upgrades.Count)
        {
            return _noSuchUpgrade;
        }

        if (upgrades.Owns(input.Row))
        {
            return _alreadyUpgraded;
        }

        return coins.Read<long>(IdleModule.CoinCount)[0] >= upgrades.Cost(input.Row)
            ? ActionVerdict.Accepted
            : _tooFewCoins;
    }

    public void Apply(in SystemContext context, in Purchase input)
    {
        var purse = coins.Write<long>(IdleModule.CoinCount);
        purse[0] = DMath.Subtract(purse[0], upgrades.Cost(input.Row));
        upgrades.Buy(input.Row);
    }
}
