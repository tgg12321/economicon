// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// Posts an amount to a row of the ledger as the row's next decimal digit, so a row reads as the amounts it
/// was given in the order they were applied: 123 is 1, then 2, then 3. An amount under 1 is not valid.
/// </summary>
internal sealed class PostingAction(TableStore ledger) : IAction<Posting>
{
    private const int DigitBase = 10;

    // A row keeps its latest twelve digits, so a run of any length never overflows it.
    private const long DigitsKept = 1_000_000_000_000;

    public bool Validate(in SystemContext context, in Posting input) => input.Amount > 0;

    public void Apply(in SystemContext context, in Posting input)
    {
        var rows = ledger.Write<long>(PostingsModule.Column);
        rows[input.Row] = ((rows[input.Row] * DigitBase) + input.Amount) % DigitsKept;
    }
}
