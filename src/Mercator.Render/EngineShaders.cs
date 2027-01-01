// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Mercator.Core;

namespace Mercator.Render;

/// <summary>Engine shader inputs available to presentation mods.</summary>
public sealed class EngineShaders
{
    /// <summary>Sprite texture and tint. Filtering is selected by Material.</summary>
    public NamespacedId Sprite { get; } = new("engine:sprite");

    /// <summary>Unlit solid mesh.</summary>
    public NamespacedId Mesh { get; } = new("engine:mesh");

    /// <summary>Unlit mesh with a point-sampled texture.</summary>
    public NamespacedId TexturedMesh { get; } = new("engine:mesh-textured");

    /// <summary>Solid mesh shaded by the pass's sun and ambient light (<see cref="SceneLight"/>).</summary>
    public NamespacedId LitMesh { get; } = new("engine:mesh-lit");

    private readonly ShaderDescription[] _shaders;

    /// <summary>Build the catalogue once before submitting frames.</summary>
    public EngineShaders()
    {
        _shaders =
        [
            new(Sprite, new(StringComparer.Ordinal)
            {
                ["colour"] = ShaderParameter.Colour,
                ["texture"] = ShaderParameter.Texture,
            }),
            new(Mesh, new(StringComparer.Ordinal)
            {
                ["colour"] = ShaderParameter.Colour,
                ["opacity"] = ShaderParameter.Number,
            }),
            new(TexturedMesh, new(StringComparer.Ordinal)
            {
                ["colour"] = ShaderParameter.Colour,
                ["opacity"] = ShaderParameter.Number,
                ["texture"] = ShaderParameter.Texture,
            }),
            new(LitMesh, new(StringComparer.Ordinal)
            {
                ["colour"] = ShaderParameter.Colour,
                ["opacity"] = ShaderParameter.Number,
            }),
        ];
        All = Array.AsReadOnly(_shaders);
    }

    /// <summary>Every supported shader, in listing order.</summary>
    public IReadOnlyList<ShaderDescription> All { get; }

    /// <summary>Returns the shared description, or null for an unknown shader.</summary>
    public ShaderDescription? Resolve(NamespacedId id)
    {
        foreach (var shader in _shaders)
        {
            if (shader.Id == id)
            {
                return shader;
            }
        }

        return null;
    }

    /// <summary>Returns the compiled variant selected by a prepared material.</summary>
    public ShaderDescription ForMesh(MeshMaterial material) =>
        material.Parameters?.Program.Description ?? Resolve(material.IsLit ? LitMesh : material.Texture is null ? Mesh : TexturedMesh)!;

    /// <summary>Lists every shader ID with its input names and types.</summary>
    public string ToJson()
    {
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartArray();
            foreach (var shader in _shaders)
            {
                json.WriteStartObject();
                json.WriteString("id", shader.Id.ToString());
                json.WriteStartObject("parameters");
                foreach (var pair in shader.Parameters)
                {
                    json.WriteString(pair.Key, pair.Value.ToString());
                }

                json.WriteEndObject();
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        return Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
    }
}
