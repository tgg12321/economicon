// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Sim;

namespace Mercator.Persistence.Tests;

/// <summary>Adds an amount to one row of the ledger: the action the test module's command type runs.</summary>
internal sealed class PostingAction(TableStore ledger) : IAction<Posting>
{
    /// <summary>Why the action refuses a posting to a row the ledger does not have.</summary>
    internal const string NoSuchRow = "a:no-such-row";

    private readonly ActionVerdict _noSuchRow = ActionVerdict.RejectedBecause(new NamespacedId(NoSuchRow));

    public ActionVerdict Validate(in SystemContext context, in Posting input) =>
        input.Row >= 0 && input.Row < ledger.RowCount ? ActionVerdict.Accepted : _noSuchRow;

    public void Apply(in SystemContext context, in Posting input) =>
        ledger.Write<long>(TradeModule.Column)[input.Row] += input.Amount;
}
