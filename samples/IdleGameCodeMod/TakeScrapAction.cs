// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace IdleGameCodeMod;

/// <summary>
/// Taking scrap out of the heap, the one thing this mod lets a player ask of a tick. It checks before it
/// writes: an order for none, for less than none, or for more scrap than the heap holds is refused and the
/// heap is left as it was, so every peer of a game reaches the same heap from the same orders.
/// </summary>
internal sealed class TakeScrapAction(TableStore heap) : IAction<Haul>
{
    private readonly ActionVerdict _notInTheHeap = ActionVerdict.RejectedBecause(SalvageModule.NotInTheHeap);

    public ActionVerdict Validate(in SystemContext context, in Haul input) =>
        input.Units > 0
        && input.Units <= heap.Read<long>(SalvageModule.ScrapInTheHeap)[SalvageModule.TheHeap]
            ? ActionVerdict.Accepted
            : _notInTheHeap;

    public void Apply(in SystemContext context, in Haul input)
    {
        heap.Write<long>(SalvageModule.ScrapInTheHeap)[SalvageModule.TheHeap] -= input.Units;
        heap.Write<long>(SalvageModule.ScrapTakenOut)[SalvageModule.TheHeap] += input.Units;
    }
}
