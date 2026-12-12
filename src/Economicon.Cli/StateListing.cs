// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>A page of one of the lists a verb prints, with what that list holds in all.</summary>
/// <param name="Total">How many entries the list has in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Listed">This page of them, in the order the list keeps them.</param>
internal sealed record StateListing<T>(long Total, long Skipped, int Limit, IReadOnlyList<T> Listed);
