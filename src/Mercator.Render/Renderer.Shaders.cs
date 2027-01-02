// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Content;
using Mercator.Core;
using Mercator.Platform;
using SDL;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    private float _seconds;

    internal ShaderForm Form => ShaderForm.Of(_app.DeviceBackend)!;
    internal App DeviceOwner => _app;
    internal bool HasArt => _loads is not null;
    internal SDL_GPUTextureFormat? BrightFormat => _brightColour;

    internal ArtTexture LoadWithMipmaps(NamespacedId id) => _loads!.Load(id, mipmaps: true);

    internal void CheckShaderLoad()
    {
        ObjectDisposedException.ThrowIf(UploadsStopped, this);
        if (InFrame)
        {
            throw new InvalidOperationException("Load shaders between frames.");
        }
    }

    internal void PrepareShaders() => _sprites.PrepareShaders();

    internal void UseShaders(PackShader[] shaders)
    {
        ReleaseShaders();
        _report.Shaders = shaders;
        _report.ShaderRefusals = [];
    }

    internal void ReportRefusals(ImmutableArray<ContentError> errors) => _report.ShaderRefusals = errors;

    private void ReleaseShaders()
    {
        foreach (var shader in _report.Shaders)
        {
            shader.Dispose();
        }
    }

    /// <inheritdoc/>
    public void UseTime(float seconds)
    {
        ThrowIfNoFrameIsRunning();
        if (!float.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        _seconds = seconds;
    }

    /// <inheritdoc/>
    public void DrawSky(MeshMaterial material)
    {
        ThrowIfNoFrameIsRunning();
        if (!_cameras.Has(RenderPass.Scene))
        {
            throw new InvalidOperationException("Give Scene a camera before drawing a sky.");
        }

        if (material.Parameters is null || material.Parameters.Program.ExtraRows > 0)
        {
            throw new ArgumentException("A sky requires a pack shader without extra vertex attributes.", nameof(material));
        }

        ThrowIfTheGlowIsOutOfRange(material);
        if (!Ready(material))
        {
            _meshesSkipped++;
            return;
        }

        _sprites.Sky(material);
    }

    private bool Ready(MeshMaterial material)
    {
        if (material.Parameters is not { } parameters)
        {
            return true;
        }

        if (parameters.Program.Owner != this)
        {
            throw new ArgumentException("Shader no longer loaded on this renderer.", nameof(material));
        }

        return parameters.Ready();
    }
}
