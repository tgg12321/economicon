// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Reports;

/// <summary>
/// The copy of the world the simulation handed over for a moment report, taken at a boundary of its own: the
/// tick it stands at, and how to write it. The copy is the simulation's answer and the writing is nobody's
/// tick, which is the whole reason the two are apart.
/// </summary>
/// <remarks>
/// A report holds one of these from the boundary the copy was taken at until
/// <see cref="MomentReport.TheSaveWritten"/> has written it, because the copy is what the save is made of
/// and the world has gone on ticking since.
/// </remarks>
/// <param name="Tick">
/// The tick the copied world stands at. A report never labels this as the state its picture shows
/// (<see cref="PictureOfTheMoment.ShownTick"/>).
/// </param>
/// <param name="Write">
/// Writes the copy as a save, run on the report's own thread; null where the simulation copied nothing, and
/// then <paramref name="NotCopied"/> says why.
/// </param>
/// <param name="NotCopied">
/// Why the simulation copied nothing - a world that faulted, a copy refused because the ones before it are
/// still being written - and null where it copied.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StateOfTheMoment(long Tick, WriteTheState? Write, string? NotCopied);
