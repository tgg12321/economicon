// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using SDL;

namespace Mercator.Render;

internal sealed unsafe partial class SpriteQueue
{
    private ShaderDraw[] _shaderDraws = [];
    private MeshBuffer<MeshVertex>? _skyVertices;
    private MeshBuffer<MeshInstance>? _skyInstance;
    private MeshMaterial _sky;
    private ShaderDraw _skyDraw;
    private ShaderView _view;
    private bool _drawsShaders;

    internal void PrepareShaders()
    {
        if (_shaderDraws.Length == 0)
        {
            _shaderDraws = new ShaderDraw[_meshes.Length];
        }

        _skyVertices ??= new MeshBuffer<MeshVertex>(_app, 3);
        _skyInstance ??= new MeshBuffer<MeshInstance>(_app, 1);
    }

    internal void Sky(MeshMaterial material)
    {
        if (_sky.Parameters is not null)
        {
            throw new InvalidOperationException("Only one sky can be drawn per scene.");
        }

        _sky = material;
        material.Parameters!.Capture(ref _skyDraw, Matrix4x4.Identity);
        _drawsShaders = true;
    }

    internal void UploadShaders(SDL_GPUCommandBuffer* commands, PassCameras cameras, SceneLightConstants light, float seconds)
    {
        if (!_drawsShaders)
        {
            return;
        }

        _view = cameras.ShaderView(light, seconds);
        if (_sky.Parameters is null)
        {
            return;
        }

        _skyVertices!.Upload(commands,
        [
            new(new Vector3(-1, -1, 1), default, Vector2.UnitY, 0),
            new(new Vector3(3, -1, 1), default, new Vector2(2, 1), 0),
            new(new Vector3(-1, 3, 1), default, new Vector2(0, -1), 0),
        ]);
        _skyInstance!.Upload(commands,
            [new MeshInstance(Matrix4x4.Identity, _sky.Colour.Fractions * _sky.Opacity, default)]);
    }

    private void DrawSky(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass)
    {
        var shader = _sky.Parameters!.Program;
        shader.Pipeline(false).DrawPack(commands, pass, _skyVertices!, null, _skyInstance!, 0,
            ref _skyDraw, _view, _sky.Colour.Fractions * _sky.Opacity, shader.Samplers, _nearest);
    }

    private void DisposeSky()
    {
        _skyInstance?.Dispose();
        _skyVertices?.Dispose();
    }

    private void ResetShaders()
    {
        if (_drawsShaders)
        {
            _sky = default;
            _skyDraw = default;
            _shaderDraws.AsSpan(0, _meshCount).Clear();
            _drawsShaders = false;
        }
    }
}
