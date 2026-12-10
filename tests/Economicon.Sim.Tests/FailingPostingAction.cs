// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// Adds an amount to a row of a ledger, and throws instead of posting on one chosen apply: the action of a
/// module whose own code fails partway through a tick's commands, which is what a test of a failed tick's
/// leftovers needs. It throws once, so the tick after the failed one gets through.
/// </summary>
/// <param name="ledger">The store the action posts to.</param>
/// <param name="failsOnApply">Which apply throws, counted from 1 over the action's whole life.</param>
internal sealed class FailingPostingAction(TableStore ledger, int failsOnApply) : IAction<Posting>
{
    /// <summary>What the apply that fails throws, which is how a test tells its failure from another.</summary>
    internal const string Failure = "the action's own failure";

    private int _applies;

    public ActionVerdict Validate(in SystemContext context, in Posting input) => ActionVerdict.Accepted;

    public void Apply(in SystemContext context, in Posting input)
    {
        _applies++;
        if (_applies == failsOnApply)
        {
            throw new InvalidOperationException(Failure);
        }

        ledger.Write<long>(ActingModule.Column)[input.Row] += input.Change;
    }
}
