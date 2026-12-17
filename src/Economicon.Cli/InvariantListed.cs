// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>One rule a run's world is held to: its ID and the module that registered it.</summary>
internal sealed record InvariantListed(string Invariant, string Module);
