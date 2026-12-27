// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// Arming the one fault the game can be asked to plant in itself. The action only writes down which good
/// the fault is on; the price itself is moved by <see cref="IdleModule.Planting"/> at the close of the tick,
/// because everything that moves a price clamps it to the good's band and the market's own drift runs after
/// the commands.
/// </summary>
internal sealed class PlantFaultAction(TableStore planted, int goods) : IAction<PlantedFault>
{
    private readonly ActionVerdict _noSuchGood = ActionVerdict.RejectedBecause(IdleModule.NoSuchGood);

    public ActionVerdict Validate(in SystemContext context, in PlantedFault input) =>
        input.Good >= 0 && input.Good < goods ? ActionVerdict.Accepted : _noSuchGood;

    // Plus one, because a store opens at nought and nought is the first good's own row.
    public void Apply(in SystemContext context, in PlantedFault input) =>
        planted.Write<long>(IdleModule.PlantedGood)[0] = input.Good + 1;
}
