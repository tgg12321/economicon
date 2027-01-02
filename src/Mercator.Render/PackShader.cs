// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Mercator.Content;
using Mercator.Platform;
using SDL;

namespace Mercator.Render;

internal sealed class PackShader(
    ShaderDescription description, ContentLocation source, ShaderValues defaults, int extraRows, bool solid,
    ShaderCode vertex, ShaderCode fragment) : IDisposable
{
    internal int ExtraRows => extraRows;
    internal bool IsSolid => solid;
    internal SamplerChoice[] Sampling { get; } = [.. (defaults.Textures ?? []).Select(SamplerChoice.Of)];
    internal Renderer? Owner { get; private set; }

    private MeshPipeline?[] _pipelines = [];
    private MeshPipeline?[] _pending = [];

    private static int? ExtraRowsOf(string? stream) => stream switch
    {
        null => 0,
        "float4" => 1,
        "float4x2" => 2,
        "float4x3" => 3,
        _ => null,
    };

    internal void Create(Renderer owner, App app)
    {
        Owner = owner;
        PreparePipelines(owner, app, owner.SceneSamples);
        ApplyPipelines();
    }

    internal void PreparePipelines(Renderer owner, App app, SDL_GPUSampleCount samples)
    {
        _pending = new MeshPipeline?[4];
        for (var at = 0; at < _pending.Length; at++)
        {
            var format = IsBrightAt(at) ? owner.BrightFormat : OffscreenTarget.Format;
            if (format is { } colour)
            {
                _pending[at] = new MeshPipeline(
                    app, colour, owner.SceneDepthFormat, MeshShading.Pack, opaque: (at & 1) != 0, samples, this);
            }
        }
    }

    internal void ApplyPipelines()
    {
        (_pipelines, _pending) = (_pending, _pipelines);
        DiscardPending();
    }

    internal void DiscardPending()
    {
        foreach (var pipeline in _pending)
        {
            pipeline?.Dispose();
        }

        _pending = [];
    }

    private static bool IsBrightAt(int at) => (at & 2) != 0;

    internal MeshPipeline Pipeline(bool solid, bool isBright) => _pipelines[(solid ? 1 : 0) + (isBright ? 2 : 0)]!;

    public void Dispose()
    {
        foreach (var pipeline in _pipelines)
        {
            pipeline?.Dispose();
        }

        DiscardPending();
        Owner = null;
    }

    internal ShaderDescription Description => description;
    internal ShaderValues Defaults => defaults;
    internal ShaderCode Vertex { get; } = vertex;
    internal ShaderCode Fragment { get; } = fragment;

    internal static PackShader? Read(BoundDef def, ShaderDef shader, ShaderInputs inputs,
        ContentLookup lookup, ShaderForm form)
    {
        if (shader.Layout != 1)
        {
            inputs.Refuse("layout", $"Expected shader layout 1, got {shader.Layout}.");
            return null;
        }

        if (ExtraRowsOf(shader.Extra) is not { } extraRows)
        {
            inputs.Refuse("extra", "The optional vertex stream must be float4, float4x2 or float4x3.");
            return null;
        }

        if (shader.Blend is not (null or "opaque" or "translucent"))
        {
            inputs.Refuse("blend", $"Expected 'opaque' or 'translucent', got '{shader.Blend}'.");
            return null;
        }

        var parameters = inputs.Check(shader.Defaults);
        var vertex = ShaderCode.Read(lookup, form, shader.Vertex, true, inputs.Refuse, out var vertexNeeds);
        var fragment = ShaderCode.Read(lookup, form, shader.Fragment, false, inputs.Refuse, out var fragmentNeeds);
        vertexNeeds?.CheckVertex(extraRows, reason => inputs.Refuse("vertex.spv", $"{shader.Vertex.Spv} {reason}"));
        fragmentNeeds?.CheckFragment(
            shader.Defaults.Textures?.Length ?? 0, vertexNeeds, reason => inputs.Refuse("fragment.spv", $"{shader.Fragment.Spv} {reason}"));
        return vertex is null || fragment is null ? null :
            new PackShader(
                new ShaderDescription(def.Id, parameters), def.Where, shader.Defaults, extraRows, shader.Blend is not "translucent",
                vertex, fragment);
    }

    internal void WriteJson(Utf8JsonWriter json)
    {
        json.WriteStartObject();
        json.WriteString("id", Description.Id.ToString());
        json.WriteString("pack", source.Pack);
        json.WriteString("path", source.Path);
        json.WriteNumber("layout", 1);
        if (extraRows > 0)
        {
            json.WriteString("extra", extraRows == 1 ? "float4" : $"float4x{extraRows}");
        }

        json.WriteString("blend", solid ? "opaque" : "translucent");
        Stage("vertex", Vertex);
        Stage("fragment", Fragment);
        json.WriteStartObject("defaults");
        WriteValues(json, "colours", defaults.Colours ?? []);
        WriteValues(json, "numbers", defaults.Numbers ?? []);
        WriteValues(json, "textures", defaults.Textures ?? []);
        json.WriteEndObject();
        json.WriteEndObject();

        void Stage(string name, ShaderCode code)
        {
            json.WriteStartObject(name);
            json.WriteString("pack", code.Pack);
            json.WriteString("path", code.Path);
            json.WriteEndObject();
        }
    }

    private static void WriteValues<T>(Utf8JsonWriter json, string name, ShaderValue<T>[] values)
    {
        json.WriteStartArray(name);
        foreach (var item in values)
        {
            json.WriteStartObject();
            json.WriteString("name", item.Name);
            switch (item.Value)
            {
                case string id:
                    json.WriteString("value", id);
                    WriteSampling(json, item as ShaderTexture);
                    break;
                case Mercator.Core.Fixed64 number:
                    json.WriteNumber("value", (float)number);
                    break;
                case long[] channels:
                    json.WriteStartArray("value");
                    foreach (var channel in channels)
                    {
                        json.WriteNumberValue(channel);
                    }

                    json.WriteEndArray();
                    break;
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WriteSampling(Utf8JsonWriter json, ShaderTexture? texture)
    {
        json.WriteString("filter", texture?.Filter ?? "nearest");
        json.WriteString("edges", texture?.Edges ?? "clamp");
        json.WriteString("mipmaps", texture?.Mipmaps ?? "off");
    }
}
