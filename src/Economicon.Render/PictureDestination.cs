// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// Where a written picture goes: given the path <see cref="PictureWrites.Save"/> or
/// <see cref="FrameCaptures.TryCapture(OffscreenTarget, string, FrameCaptured)"/> was called with, the stream its PNG bytes are written to, which the
/// writer disposes once the picture is finished. Called on the writer's own thread, never on the thread
/// running frames. Throw <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> to say the
/// picture cannot be written there: the next save, capture or wait then throws, naming the path.
/// </summary>
public delegate Stream PictureDestination(string path);
