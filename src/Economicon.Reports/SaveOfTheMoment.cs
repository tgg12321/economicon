// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// What became of the save a moment report was asked for: the tick the world had reached when its state was
/// copied, or the reason there is no save.
/// </summary>
/// <param name="Tick">
/// The tick the saved world stands at, which the simulation reached at a boundary of its own after the
/// picture was selected. A report never labels this as the state the picture shows
/// (<see cref="PictureOfTheMoment.ShownTick"/>).
/// </param>
/// <param name="NotWritten">Why there is no save beside the manifest, and null where there is one.</param>
public readonly record struct SaveOfTheMoment(long Tick, string? NotWritten);
