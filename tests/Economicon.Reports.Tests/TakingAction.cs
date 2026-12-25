// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Reports.Tests;

/// <summary>
/// Adds what was taken to the till, and fails on one amount. The amount, not a count of calls, decides: a
/// replay of the same commands into a fresh world then fails on the same command as the run did.
/// </summary>
internal sealed class TakingAction(TableStore till) : IAction<TillPosting>
{
    /// <summary>The amount the till will not take, which brings the run down.</summary>
    internal const long JammingAmount = 1309;

    /// <summary>What the run fails with, which a replay must fail with too.</summary>
    internal const string Jammed = "The till jammed on an amount it would not take.";

    public ActionVerdict Validate(in SystemContext context, in TillPosting input) => ActionVerdict.Accepted;

    public void Apply(in SystemContext context, in TillPosting input)
    {
        if (input.Amount == JammingAmount)
        {
            throw new InvalidOperationException(Jammed);
        }

        till.Write<long>(TillModule.Column)[0] += input.Amount;
    }
}
