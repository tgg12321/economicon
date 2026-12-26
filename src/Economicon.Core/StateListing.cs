// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// A page of one of the lists a run answers, with what that list holds in all: every listing the engine hands
/// a reader is bounded, says its total and says where the next page starts (.claude/rules/visibility.md).
/// </summary>
/// <param name="Total">How many entries the list has in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Listed">This page of them, in the order the list keeps them.</param>
public sealed record StateListing<T>(long Total, long Skipped, int Limit, IReadOnlyList<T> Listed);
