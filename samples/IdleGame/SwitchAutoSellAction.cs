// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// Switching a good's auto-sell on or off. The order says nothing about stock or price: a good with an
/// empty stock keeps its order and sells again the tick something is made of it.
/// </summary>
internal sealed class SwitchAutoSellAction(TableStore orders) : IAction<StandingOrder>
{
    private readonly ActionVerdict _noSuchGood = ActionVerdict.RejectedBecause(IdleModule.NoSuchGood);

    public ActionVerdict Validate(in SystemContext context, in StandingOrder input) =>
        input.Good >= 0 && input.Good < orders.RowCount ? ActionVerdict.Accepted : _noSuchGood;

    public void Apply(in SystemContext context, in StandingOrder input) =>
        orders.Write<long>(IdleModule.SellingEachTick)[input.Good] = input.On ? 1 : 0;
}
