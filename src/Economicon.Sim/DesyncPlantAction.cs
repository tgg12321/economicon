// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The action the one command of the desync demo runs: it plants the difference the command names, in the
/// ledger, in an entity's stock, or nowhere at all. The run that plants nothing is the demo's unplanted run,
/// and it carries the same command as the other two so that the three scenario files differ in nothing but
/// what they plant.
/// </summary>
internal sealed class DesyncPlantAction(DesyncDemo demo) : IAction<DesyncPlant>
{
    // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
    private readonly ActionVerdict _noSuchPlant =
        ActionVerdict.RejectedBecause(new NamespacedId(DesyncDemoModule.NoSuchPlant));

    // The value arrives in a payload a scenario file, a peer or a player wrote, so the module states which
    // three it has rather than planting whatever the bytes held.
    public ActionVerdict Validate(in SystemContext context, in DesyncPlant input) =>
        input.Plants is >= DesyncDemoModule.PlantsNothing and <= DesyncDemoModule.PlantsInAStock
            ? ActionVerdict.Accepted
            : _noSuchPlant;

    public void Apply(in SystemContext context, in DesyncPlant input) => demo.Plant(input.Plants);
}
