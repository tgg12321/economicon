// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;
using Economicon.Sim;
using SampleBasePack;
using SampleScene.Presentation;

namespace Economicon.Cli;

/// <summary>
/// The buffers the combined frame reserves before it draws: how deep the GPU queue runs, how many sprites and
/// mesh instances one frame may hold, how many bytes of upload it carries, and how many publications of how
/// many rows the sample's scene hands over. Every one is the caller's to size, never a constant inside the
/// renderer or the host (<see cref="RendererSettings"/>), and <see cref="For"/> sizes them from the content
/// the frame draws with nothing to spare: a frame one sprite short of the scene fails the run rather than
/// drawing less of it (work/m4-frame-bench/goal.md, <c>frame-load</c>).
/// </summary>
/// <param name="FramesInFlight">How many frames the GPU may have pending at once.</param>
/// <param name="SpritesAFrame">How many sprites one frame may hold, glyphs among them.</param>
/// <param name="MeshInstancesAFrame">How many mesh instances the scene pass may hold.</param>
/// <param name="UploadBytesAFrame">How many bytes of texture and mesh upload one frame carries.</param>
/// <param name="PublicationBuffers">How many buffers the scene's publication hands over.</param>
/// <param name="PublicationRows">How many rows each of those buffers holds.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct FrameLoadBuffers(
    int FramesInFlight,
    int SpritesAFrame,
    int MeshInstancesAFrame,
    int UploadBytesAFrame,
    int PublicationBuffers,
    int PublicationRows)
{
    /// <summary>
    /// The buffers a frame of <paramref name="sprites"/> moving sprites and <paramref name="artTextures"/>
    /// loading textures over a <paramref name="width"/> by <paramref name="height"/> target needs: the
    /// field's sprites, one sprite of each loading texture, the sample's figures and the mesh's own horizon
    /// line and brackets, the readouts' glyphs and the tick and markers the sample draws over them, and one
    /// mesh instance a tile with the patches of ground under the figures and the new meshes the measured
    /// window carries to the GPU.
    /// </summary>
    internal static FrameLoadBuffers For(int sprites, int artTextures, int width, int height) =>
        new(
            RendererSettings.DefaultFramesInFlight,
            sprites
                + artTextures
                + SampleSceneModule.DefaultFigures
                + MeshField.SpritesAFrame
                + TextScreen.Glyphs
                + SceneView.MostTickCharacters
                + SceneView.MostMarkers,
            MeshField.InstancesOver(width, height) + SampleSceneModule.DefaultFigures + UploadRun.Count,
            RendererSettings.DefaultUploadBytesPerFrame,
            PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
            SampleSceneModule.DefaultFigures);
}
