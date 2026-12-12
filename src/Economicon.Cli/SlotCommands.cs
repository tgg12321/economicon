// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// What one player slot's orders came to in a run: how many were submitted to the session, how many a tick
/// applied and how many the game's own checks refused. <c>report.json</c> carries one of these for each slot
/// the scenario has (docs/formats/report-file.md).
/// </summary>
/// <param name="Slot">The player slot.</param>
/// <param name="Submitted">How many commands the run submitted for that slot.</param>
/// <param name="Applied">How many of them a tick applied.</param>
/// <param name="Rejected">How many of them a tick refused.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct SlotCommands(int Slot, long Submitted, long Applied, long Rejected);
