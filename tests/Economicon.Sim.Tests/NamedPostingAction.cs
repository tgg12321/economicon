// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// Adds an amount to the ledger's first row for the one account the module keeps, and refuses a posting to
/// any other account. The account reaches it as the key of an ID, so the verdict is a comparison of two
/// numbers and nothing on the tick path reads text.
/// </summary>
internal sealed class NamedPostingAction(TableStore ledger) : IAction<NamedPosting>
{
    /// <summary>Why the action refuses a posting to an account the module does not keep.</summary>
    internal const string NoSuchAccount = "a:no-such-account";

    // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
    private readonly ActionVerdict _noSuchAccount = ActionVerdict.RejectedBecause(new NamespacedId(NoSuchAccount));

    private readonly ulong _account = new NamespacedId(PostingsModule.Account).Key;

    public ActionVerdict Validate(in SystemContext context, in NamedPosting input) =>
        input.AccountKey == _account ? ActionVerdict.Accepted : _noSuchAccount;

    public void Apply(in SystemContext context, in NamedPosting input) =>
        ledger.Write<long>(PostingsModule.Column)[0] += input.Amount;
}
