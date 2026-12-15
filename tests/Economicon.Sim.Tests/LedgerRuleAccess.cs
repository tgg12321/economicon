// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// What the rule a <see cref="LedgerModule"/> brings does with the ledger: the three cases the access check
/// on an invariant has to tell apart.
/// </summary>
internal enum LedgerRuleAccess
{
    /// <summary>It reads the ledger and declared that it does, which is what a rule may do.</summary>
    ReadsWhatItDeclared,

    /// <summary>It reads the ledger without declaring it.</summary>
    ReadsWithoutDeclaringIt,

    /// <summary>It writes the ledger, which no rule may do, declared or not.</summary>
    WritesIt,
}
