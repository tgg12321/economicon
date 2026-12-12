// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>A page of a sweep's worlds, in seed order.</summary>
/// <param name="Total">How many worlds the sweep ran in all.</param>
/// <param name="Skipped">How many were passed over before this page (<c>--skip</c>).</param>
/// <param name="Limit">How many a page holds at most, which is the scenario's page size.</param>
/// <param name="Listed">This page of them.</param>
internal sealed record SweptWorlds(int Total, int Skipped, int Limit, IReadOnlyList<SweptWorld> Listed);
