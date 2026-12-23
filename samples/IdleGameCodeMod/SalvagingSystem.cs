// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace IdleGameCodeMod;

/// <summary>
/// The tick's work in the salvage yard: the town throws its waste on the heap at a steady rate, whatever the
/// player does, so the heap this mod keeps changes every tick of every run.
/// </summary>
internal sealed class SalvagingSystem(TableStore heap) : ISystem
{
    public void Run(in SystemContext context) =>
        heap.Write<long>(SalvageModule.ScrapInTheHeap)[SalvageModule.TheHeap] += SalvageModule.ScrapEachTick;
}
