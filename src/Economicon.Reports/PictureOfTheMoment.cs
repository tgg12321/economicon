// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Reports;

/// <summary>
/// What became of the picture a moment report was asked for: which frame the window had submitted when the
/// request selected it, the publication tick that frame drew, or the reason there is no picture.
/// </summary>
/// <param name="Frame">
/// The submitted frame the picture is of, which is how an answer naming the picture names the frame it is of
/// (<c>GameHost.TryCaptureFrame</c>).
/// </param>
/// <param name="ShownTick">
/// The publication tick the frame drew, or none where it drew no publication. This is the state the picture
/// shows, which is not the tick the save holds (<see cref="SaveOfTheMoment.Tick"/>).
/// </param>
/// <param name="NotWritten">Why there is no picture beside the manifest, and null where there is one.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PictureOfTheMoment(long Frame, long? ShownTick, string? NotWritten);
