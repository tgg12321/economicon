// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text.Json;
using Economicon.Render;

namespace Economicon.Host;

/// <summary>
/// The first picture a run drew, kept for the rest of the run: an agent reading a frame long afterwards sees
/// that the window's opening work was done before the game was shown at all, with no window to look at
/// (work/even-frames/goal.md, <i>Opening a window does not stutter from the engine's work</i>). The engine's
/// own one-off work is built before any frame is begun, so a first picture that skipped a draw or left
/// something on its way to the GPU is the game's own content still loading, and says so. It is no promise
/// that the content was ready: a frame waits neither for an upload nor for a publication, so a count of 0
/// can be a picture that was given nothing of the game to draw (docs/formats/late-frames.md).
/// </summary>
/// <param name="Frame">Which submitted frame it was, which is the first of the run.</param>
/// <param name="SpritesDrawn">The sprites it drew, which is how much of the picture it held.</param>
/// <param name="SpritesSkipped">The sprites it could not draw, their pictures not having reached the GPU.</param>
/// <param name="TexturesStillToReachTheGpu">The textures whose pixels were still on their way when it was shown.</param>
/// <param name="MeshesStillToReachTheGpu">The meshes whose vertices were still on their way when it was shown.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FirstPicture(
    long Frame,
    int SpritesDrawn,
    int SpritesSkipped,
    int TexturesStillToReachTheGpu,
    int MeshesStillToReachTheGpu)
{
    /// <summary>What the frame report says of the picture the renderer has just submitted.</summary>
    internal static FirstPicture Of(FrameReport render) =>
        new(
            render.SubmittedFrame,
            render.SpritesDrawn,
            render.SpritesSkipped,
            render.TexturesPending,
            render.MeshesPending);

    /// <summary>
    /// Writes <paramref name="first"/> onto <paramref name="json"/> under <paramref name="property"/>, or
    /// null for a run that has drawn no picture yet. Serialized outside the frame loop, as the rest of the
    /// frame report is.
    /// </summary>
    internal static void WriteTo(Utf8JsonWriter json, string property, FirstPicture? first)
    {
        if (first is not { } picture)
        {
            json.WriteNull(property);
            return;
        }

        json.WriteStartObject(property);
        json.WriteNumber("frame", picture.Frame);
        json.WriteNumber("spritesDrawn", picture.SpritesDrawn);
        json.WriteNumber("spritesSkipped", picture.SpritesSkipped);
        json.WriteNumber("texturesStillToReachTheGpu", picture.TexturesStillToReachTheGpu);
        json.WriteNumber("meshesStillToReachTheGpu", picture.MeshesStillToReachTheGpu);
        json.WriteEndObject();
    }
}
