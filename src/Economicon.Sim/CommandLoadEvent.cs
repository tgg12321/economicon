// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// What one sim event of the <c>command-load</c> world carries: a number its reader folds into the load's
/// total. Synthetic, with no game meaning: the scenario measures what ten thousand events a tick cost.
/// </summary>
/// <param name="Value">The number the reading system folds.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct CommandLoadEvent(long Value);
