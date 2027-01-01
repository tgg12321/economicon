// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Mercator.Content;
using Mercator.Platform;

namespace Mercator.Render;

internal sealed class PackShader(
    ShaderDescription description, ContentLocation source, ShaderValues defaults, bool extra,
    ShaderCode vertex, ShaderCode fragment) : IDisposable
{
    internal bool Extra => extra;
    internal uint Samplers => (uint)(defaults.Textures?.Length ?? 0);
    internal Renderer? Owner { get; private set; }
    private MeshPipeline? _opaque;
    private MeshPipeline? _transparent;

    internal void Create(Renderer owner, App app)
    {
        Owner = owner;
        _transparent = new MeshPipeline(app, OffscreenTarget.Format, owner.SceneDepthFormat, MeshShading.Pack, false, this);
        if (Samplers == 0)
        {
            _opaque = new MeshPipeline(app, OffscreenTarget.Format, owner.SceneDepthFormat, MeshShading.Pack, true, this);
        }

        Vertex = Vertex with { Bytes = [] };
        Fragment = Fragment with { Bytes = [] };
    }

    internal MeshPipeline Pipeline(bool opaque) => opaque ? _opaque! : _transparent!;

    public void Dispose()
    {
        _opaque?.Dispose();
        _transparent?.Dispose();
        Owner = null;
    }

    internal ShaderDescription Description => description;
    internal ShaderValues Defaults => defaults;
    internal ShaderCode Vertex { get; private set; } = vertex;
    internal ShaderCode Fragment { get; private set; } = fragment;

    internal static PackShader? Read(BoundDef def, ShaderDef shader, ShaderInputs inputs,
        ContentLookup lookup, ShaderForm form)
    {
        if (shader.Layout != 1)
        {
            inputs.Refuse("layout", $"Expected shader layout 1, got {shader.Layout}.");
            return null;
        }

        if (shader.Extra is not (null or "float4"))
        {
            inputs.Refuse("extra", "The optional vertex stream must be float4.");
            return null;
        }

        var parameters = inputs.Check(shader.Defaults);
        var vertex = ShaderCode.Read(lookup, form, shader.Vertex, true, inputs.Refuse);
        var fragment = ShaderCode.Read(lookup, form, shader.Fragment, false, inputs.Refuse);
        return vertex is null || fragment is null ? null :
            new PackShader(new ShaderDescription(def.Id, parameters), def.Where, shader.Defaults, shader.Extra is not null, vertex, fragment);
    }

    internal void WriteJson(Utf8JsonWriter json)
    {
        json.WriteStartObject();
        json.WriteString("id", Description.Id.ToString());
        json.WriteString("pack", source.Pack);
        json.WriteString("path", source.Path);
        json.WriteNumber("layout", 1);
        if (extra)
        {
            json.WriteString("extra", "float4");
        }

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
}
