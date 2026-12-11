// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// Posts an amount to a row of the ledger that nothing has posted to yet, and refuses one that is already
/// written. Its validation reads the state the commands before it in the tick left, so what an earlier
/// command of the tick did decides this one's verdict.
/// </summary>
internal sealed class EmptyRowPostingAction(TableStore ledger) : IAction<Posting>
{
    /// <summary>Why the action refuses a row another posting has already reached.</summary>
    internal const string RowNotEmpty = "a:row-not-empty";

    // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
    private readonly ActionVerdict _rowNotEmpty = ActionVerdict.RejectedBecause(new NamespacedId(RowNotEmpty));

    private readonly ActionVerdict _noSuchRow =
        ActionVerdict.RejectedBecause(new NamespacedId(PostingAction.NoSuchRow));

    // The row is checked before it reaches the store, for the reason PostingAction gives.
    public ActionVerdict Validate(in SystemContext context, in Posting input) =>
        (uint)input.Row >= PostingsModule.Rows ? _noSuchRow
            : ledger.Read<long>(PostingsModule.Column)[input.Row] == 0 ? ActionVerdict.Accepted : _rowNotEmpty;

    public void Apply(in SystemContext context, in Posting input) =>
        ledger.Write<long>(PostingsModule.Column)[input.Row] = input.Amount;
}
