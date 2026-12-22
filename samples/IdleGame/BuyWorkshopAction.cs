// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// Buying another workshop: the coins its kind's cost curve asks for, and the workshop that stands from the
/// next tick on. Validation is here rather than in whatever asked for the purchase, so a player, a mod and a
/// bot are all held to it.
/// </summary>
internal sealed class BuyWorkshopAction(Workshops workshops, TableStore coins) : IAction<Purchase>
{
    private readonly ActionVerdict _noSuchWorkshop = ActionVerdict.RejectedBecause(IdleModule.NoSuchWorkshop);
    private readonly ActionVerdict _noRoomForMore = ActionVerdict.RejectedBecause(IdleModule.NoRoomForMore);
    private readonly ActionVerdict _tooFewCoins = ActionVerdict.RejectedBecause(IdleModule.TooFewCoins);

    public ActionVerdict Validate(in SystemContext context, in Purchase input)
    {
        if (input.Kind < 0 || input.Kind >= workshops.KindCount)
        {
            return _noSuchWorkshop;
        }

        if (workshops.Owned(input.Kind) >= workshops.MostOwned(input.Kind))
        {
            return _noRoomForMore;
        }

        return coins.Read<long>(IdleModule.CoinCount)[0] >= workshops.NextCost(input.Kind)
            ? ActionVerdict.Accepted
            : _tooFewCoins;
    }

    public void Apply(in SystemContext context, in Purchase input)
    {
        var purse = coins.Write<long>(IdleModule.CoinCount);
        purse[0] = DMath.Subtract(purse[0], workshops.NextCost(input.Kind));
        workshops.Buy(in context, input.Kind);
    }
}
