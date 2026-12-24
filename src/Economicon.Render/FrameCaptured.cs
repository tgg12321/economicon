// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// Told that a capture has finished, on the capture thread and never on the thread running frames, so a
/// caller can serialize and send its own answer there. Throw <see cref="IOException"/> or
/// <see cref="UnauthorizedAccessException"/> to say the answer could not be sent: the next
/// <see cref="FrameCaptures.WaitForEveryCapture"/> then throws, naming the path.
/// </summary>
public delegate void FrameCaptured(CapturedFrame frame);
