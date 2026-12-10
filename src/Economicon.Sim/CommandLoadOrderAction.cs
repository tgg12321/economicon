// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The action every command of the <c>command-load</c> world runs: it puts an amount in one row of the
/// load's orders, and refuses an order of nothing, which is what a tenth of the scenario's commands are.
/// </summary>
internal sealed class CommandLoadOrderAction(CommandLoad load) : IAction<CommandLoadOrder>
{
    // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
    private readonly ActionVerdict _notPositive =
        ActionVerdict.RejectedBecause(new NamespacedId(CommandLoadModule.AmountNotPositive));

    private readonly ActionVerdict _noSuchRow =
        ActionVerdict.RejectedBecause(new NamespacedId(CommandLoadModule.NoSuchRow));

    // The row comes from a payload a player, a peer or a save wrote, so it is checked here: an action that
    // took it as given would reach past its store's rows for whatever number the bytes held.
    public ActionVerdict Validate(in SystemContext context, in CommandLoadOrder input) =>
        (uint)input.Row >= CommandLoadModule.Rows ? _noSuchRow
            : input.Amount > 0 ? ActionVerdict.Accepted : _notPositive;

    public void Apply(in SystemContext context, in CommandLoadOrder input) => load.Apply(in input);
}
