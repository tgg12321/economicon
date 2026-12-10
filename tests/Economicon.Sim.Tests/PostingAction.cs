// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// Posts an amount to a row of the ledger as the row's next decimal digit, so a row reads as the amounts it
/// was given in the order they were applied: 123 is 1, then 2, then 3. A posting marked as taken out again
/// is subtracted instead. An amount under 1 is not valid.
/// </summary>
internal sealed class PostingAction(TableStore ledger) : IAction<Posting>
{
    /// <summary>Why the action refuses an amount that is not a digit of its own.</summary>
    internal const string AmountNotPositive = "a:amount-not-positive";

    /// <summary>Why the action refuses a row the ledger does not have.</summary>
    internal const string NoSuchRow = "a:no-such-row";

    private const int DigitBase = 10;

    // A row keeps its latest twelve digits, so a run of any length never overflows it.
    private const long DigitsKept = 1_000_000_000_000;

    // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
    private readonly ActionVerdict _notPositive =
        ActionVerdict.RejectedBecause(new NamespacedId(AmountNotPositive));

    private readonly ActionVerdict _noSuchRow = ActionVerdict.RejectedBecause(new NamespacedId(NoSuchRow));

    // The row comes from a payload a player, a peer or a save wrote, so it is checked here: an action that
    // took it as given would reach past its store's rows for whatever number the bytes held.
    public ActionVerdict Validate(in SystemContext context, in Posting input) =>
        (uint)input.Row >= PostingsModule.Rows ? _noSuchRow
            : input.Amount > 0 ? ActionVerdict.Accepted : _notPositive;

    public void Apply(in SystemContext context, in Posting input)
    {
        var rows = ledger.Write<long>(PostingsModule.Column);
        rows[input.Row] = ((rows[input.Row] * DigitBase) + input.Change) % DigitsKept;
    }
}
