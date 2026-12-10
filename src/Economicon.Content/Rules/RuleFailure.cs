// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Why a rule gave no result for a row: the operation that failed, as the printed form of the rule names it,
/// what went wrong, and the place in the content file the operation was written at.
/// </summary>
public readonly record struct RuleFailure(RuleFailureKind Kind, string Operation, RulePosition Position);
