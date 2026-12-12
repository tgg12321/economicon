// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// An order the playback's world refused, in the fields a run's report gives its own refusals, so a tool
/// compares a run with its playback line by line.
/// </summary>
internal sealed record ReplayRejection(long Tick, int Slot, long Sequence, string Type, string Reason);
