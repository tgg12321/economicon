// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Content;
using Mercator.Core;
using Mercator.Platform;

namespace Mercator.Render;

public sealed partial class PackMaterials
{
    private const int MaxShaders = 32;
    private Dictionary<NamespacedId, PackShader> _programs = [];

    /// <summary>
    /// Load between frames, on the thread that runs them. The renderer must use this pack set's art. A refused load
    /// leaves the shaders and materials of the last good one in use.
    /// </summary>
    public ContentLoad LoadWithShaders(PackSet packs, DefTypeRegistry defTypes, RuleValueCatalogue values,
        Renderer renderer, params ReadOnlySpan<ContentCheck> later)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(renderer);
        renderer.CheckShaderLoad();
        var candidate = new PackMaterials();
        var isUsed = false;
        try
        {
            var load = ContentLoad.Of(packs, defTypes, values, [.. later, candidate.ChecksOf(packs.Lookup, renderer)]);
            renderer.ReportRefusals(load.Errors);
            if (load.Ok)
            {
                isUsed = true;
                (_programs, _defs) = (candidate._programs, candidate._defs);
                _prepared.Clear();
                renderer.UseShaders([.. _programs.Values]);
            }

            return load;
        }
        finally
        {
            if (!isUsed)
            {
                foreach (var program in candidate._programs.Values)
                {
                    program.Dispose();
                }
            }
        }
    }

    private ContentCheck ChecksOf(ContentLookup lookup, Renderer renderer) => (defs, faults) =>
    {
        foreach (var def in defs)
        {
            if (def.Value is ShaderDef shader)
            {
                ReadShader(def, shader, lookup, renderer, faults);
            }
        }

        if (faults.Count == 0)
        {
            LoadMaterials(defs, faults, lookup);
        }

        if (faults.Count == 0)
        {
            CreatePipelines(renderer, defs, lookup, faults);
        }
    };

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
            if (program.Sampling.Length > 0 && !renderer.HasArt)
            {
                inputs.Refuse("defaults.textures", "The renderer needs an art source for texture inputs.");
            }

            _programs.Add(def.Id, program);
        }
    }
}
