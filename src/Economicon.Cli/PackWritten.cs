// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>One pack a write left behind: its ID and how many defs its folder holds.</summary>
internal sealed record PackWritten(string Id, int Defs);
