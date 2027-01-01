// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

/// <summary>
/// Takes a captured frame's pixels on the capture thread, in the order the captures were begun. They are four
/// bytes each, red first and the top row first, and are gone once this returns.
/// </summary>
public delegate void FramePixelsArrived(ReadOnlySpan<byte> rgba, int width, int height, long number);
