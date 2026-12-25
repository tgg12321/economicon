// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Reports;

namespace Economicon.Host;

/// <summary>
/// What a game does on the simulation thread, between two ticks, to copy its world for a moment report: it
/// copies and answers the copy, which the report's own thread writes later
/// (<see cref="Economicon.Reports.MomentBeingCollected"/>).
/// </summary>
/// <remarks>
/// It runs where a tick runs and nothing else is reading the stores it copies, so the copying is a tick's
/// own cost: keep it to the copy and leave the compressing and the file to <see cref="WriteTheState"/>. A
/// throw from it faults the simulation, as a throw from a tick does.
/// </remarks>
/// <param name="tick">The tick the world stands at, which the copy is of.</param>
public delegate StateOfTheMoment CopyTheState(long tick);
