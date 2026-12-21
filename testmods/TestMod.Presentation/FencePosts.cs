// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;

namespace TestMod.Presentation;

/// <summary>Two posts cut from one generated mesh, painted together.</summary>
public sealed class FencePosts : IDisposable
{
    private readonly Mesh _mesh;
    private readonly EngineShaders _shaders = new();

    /// <summary>Reserve one rectangle for both posts.</summary>
    public FencePosts(IRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        _mesh = renderer.CreateMesh(4, 6);
        Shader = _shaders.ForMesh(default);
    }

    /// <summary>The shader selected for the posts.</summary>
    public ShaderDescription Shader { get; private set; }

    /// <summary>Whether a new height is still on its way to the GPU.</summary>
    public bool IsPending => _mesh.IsPending;

    /// <summary>Regenerate the two-unit-wide post around its centre.</summary>
    public Task ResizeAsync(float halfHeight)
    {
        Vector3[] points = [new(-1, -halfHeight, 0), new(1, -halfHeight, 0),
            new(1, halfHeight, 0), new(-1, halfHeight, 0)];
        Vector2[] uv = [Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY];
        return _mesh.UpdateAsync(points, new Vector3[4], uv, new uint[] { 0, 1, 2, 0, 2, 3 });
    }

    /// <summary>Paint both posts with the supplied pack material.</summary>
    public void Draw(IRenderer renderer, MeshMaterial material)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        Shader = _shaders.ForMesh(material);
        var white = new Rgba(255, 255, 255, 255);
        renderer.DrawMesh(_mesh, material, Matrix4x4.CreateTranslation(-4, 0, .5f), white);
        renderer.DrawMesh(_mesh, material, Matrix4x4.CreateTranslation(4, 0, .5f), white);
    }

    /// <inheritdoc/>
    public void Dispose() => _mesh.Dispose();
}
