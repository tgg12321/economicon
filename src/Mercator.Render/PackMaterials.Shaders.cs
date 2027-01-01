// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Content;
using Mercator.Core;
using Mercator.Platform;

namespace Mercator.Render;

public sealed partial class PackMaterials
{
    private const int MaxShaders = 32;
    private readonly Dictionary<NamespacedId, PackShader> _programs = [];

    /// <summary>Load on the loading thread before frames. The renderer must use this pack set's art.</summary>
    public ContentLoad LoadWithShaders(PackSet packs, DefTypeRegistry defTypes, RuleValueCatalogue values,
        Renderer renderer, params ReadOnlySpan<ContentCheck> later)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(renderer);
        renderer.CheckShaderLoad();
        _programs.Clear();
        _prepared.Clear();
        _defs.Clear();
        var load = ContentLoad.Of(packs, defTypes, values, [.. later, Check]);
        if (!load.Ok)
        {
            foreach (var program in _programs.Values)
            {
                program.Dispose();
            }

            _programs.Clear();
            _defs.Clear();
        }

        renderer.ReportShaders([.. _programs.Values], load.Errors);
        return load;

        void Check(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
        {
            foreach (var def in defs)
            {
                if (def.Value is ShaderDef shader)
                {
                    ReadShader(def, shader, packs.Lookup, renderer, faults);
                }
            }

            if (faults.Count == 0)
            {
                LoadMaterials(defs, faults, packs.Lookup);
            }

            if (faults.Count == 0)
            {
                CreatePipelines(renderer, defs, packs.Lookup, faults);
            }
        }
    }

    private void CreatePipelines(Renderer renderer, ImmutableArray<BoundDef> defs, ContentLookup lookup,
        ICollection<ContentError> faults)
    {
        foreach (var def in defs)
        {
            if (def.Value is not ShaderDef)
            {
                continue;
            }

            var program = _programs[def.Id];
            try
            {
                renderer.PrepareShaders();
                program.Create(renderer, renderer.DeviceOwner);
            }
            catch (PlatformException error)
            {
                var stage = error.Message.Contains(".vert", StringComparison.Ordinal) ? "vertex" : "fragment";
                new ShaderInputs(def, lookup, faults).Refuse(stage + "." + renderer.Form.FileExtension, error.Message);
            }
        }
    }

    private void ReadShader(BoundDef def, ShaderDef shader, ContentLookup lookup, Renderer renderer,
        ICollection<ContentError> faults)
    {
        var inputs = new ShaderInputs(def, lookup, faults);
        if (_programs.Count >= MaxShaders || _shaders.Resolve(def.Id) is not null)
        {
            inputs.Refuse("id", $"Expected at most {MaxShaders} shaders with IDs distinct from engine shaders.");
            return;
        }

        if (PackShader.Read(def, shader, inputs, lookup, renderer.Form) is { } program)
        {
            if (program.Samplers > 0 && !renderer.HasArt)
            {
                inputs.Refuse("defaults.textures", "The renderer needs an art source for texture inputs.");
            }

            _programs.Add(def.Id, program);
        }
    }
}
