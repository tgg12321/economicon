// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// What became of one capture, handed to its <see cref="FrameCaptured"/> once the PNG is complete and
/// readable, or once it could not be written.
/// </summary>
/// <param name="Path">The path the capture was asked for.</param>
/// <param name="Width">The width in pixels the capture was begun at, whatever its target is now.</param>
/// <param name="Height">The height in pixels the capture was begun at.</param>
/// <param name="Failure">Why the picture is not on disk, or null when it is.</param>
public readonly record struct CapturedFrame(string Path, int Width, int Height, Exception? Failure);
