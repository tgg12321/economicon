// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Content;
using Mercator.Core;

namespace Mercator.Render;

/// <summary>
/// One content load's mesh materials. Register in the module, pass Load to ContentLoad.Of.
/// Pack colours are straight RGBA bytes, opacity a number from zero to one.
/// </summary>
public sealed class PackMaterials
{
    private readonly EngineShaders _shaders = new();
    private readonly Dictionary<NamespacedId, MaterialDef> _defs = [];

    private readonly Dictionary<NamespacedId, (Rgba Colour, float Opacity, ArtTexture? Art, bool Lit)> _prepared = [];

    /// <summary>Register MaterialDef under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId DefType => new("engine:material");

    /// <summary>Validate the merged defs on the loading thread, retaining the field's last writer.</summary>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);
        _defs.Clear();
        _prepared.Clear();
        foreach (var def in defs)
        {
            if (def.Value is not MaterialDef material)
            {
                continue;
            }

            Validate(def, material, faults);
        }

        if (faults.Count != 0)
        {
            _defs.Clear();
        }
    }

    /// <summary>
    /// After a successful load, call on the loading thread before publishing this table to frames.
    /// Use a renderer backed by PackArt. No file read or upload is awaited.
    /// </summary>
    public void Prepare(IRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        _prepared.Clear();
        foreach (var (id, def) in _defs)
        {
            var art = def.Texture is null ? null : renderer.LoadTexture(new NamespacedId(def.Texture));
            var c = def.Colour;
            var colour = new Rgba(Channel(c[0]), Channel(c[1]), Channel(c[2]), (byte)c[3]);
            _prepared.Add(id, (colour, (float)def.Opacity, art, new NamespacedId(def.Shader) == _shaders.LitMesh));

            // Same nearest-byte premultiplication as the PNG decoder.
            byte Channel(long value) => (byte)(((value * c[3]) + 127) / 255);
        }
    }

    /// <summary>Skip this draw when the ID is unknown or its texture is pending or failed.</summary>
    public bool TryResolve(NamespacedId id, out MeshMaterial material)
    {
        if (!_prepared.TryGetValue(id, out var entry) || entry.Art is { IsReady: false })
        {
            material = default;
            return false;
        }

        material = entry.Lit
            ? MeshMaterial.Lit(entry.Colour, entry.Opacity)
            : new MeshMaterial(entry.Colour, entry.Art?.Loaded, entry.Opacity);
        material = material with { Glow = (float)StrengthOf(_defs[id]) };
        return true;
    }

    /// <summary>The original texture error, including its source, or null if no failure was reported.</summary>
    public Exception? Failure(NamespacedId id) =>
        _prepared.TryGetValue(id, out var entry) ? entry.Art?.Failure : null;

    private static bool IsOutside(Fixed64 value, int most) => value.Raw < 0 || value > most;

    private static Fixed64 StrengthOf(MaterialDef material) => material.Glow?.Strength ?? Fixed64.One;

    private void Validate(BoundDef def, MaterialDef material, ICollection<ContentError> faults)
    {
        var shader = NamespacedId.ReasonItIsNotAnId(material.Shader) is null
            ? _shaders.Resolve(new NamespacedId(material.Shader))
            : null;
        if (shader is null || shader.Id == _shaders.Sprite)
        {
            Report("shader", $"'{material.Shader}' is not an engine mesh shader.");
            return;
        }

        if (material.Colour.Length != 4 || material.Colour.Any(channel => channel is < 0 or > 255))
        {
            Report("colour", "Expected four RGBA bytes (0 to 255).");
        }

        if (IsOutside(material.Opacity, 1))
        {
            Report("opacity", "Expected a number from zero to one.");
        }

        if (IsOutside(StrengthOf(material), MeshMaterial.MostGlow))
        {
            Report("glow", $"Expected a number from zero to {MeshMaterial.MostGlow}.");
        }

        if (shader.Parameters.ContainsKey("texture"))
        {
            if (material.Texture is null || NamespacedId.ReasonItIsNotAnId(material.Texture) is not null)
            {
                Report("texture", "Expected a texture ID of the form pack:name.");
            }
        }
        else if (material.Texture is not null)
        {
            Report("texture", $"Shader '{shader.Id}' has no texture input.");
        }

        _defs.Add(def.Id, material);

        void Report(string field, string message) =>
            faults.Add(new ContentError(ContentErrorKind.WrongFieldType, ContentStage.Checks,
                def.WhereOf(field) ?? (field is "texture" ? def.WhereOf("shader") : null) ?? def.Where, $"Material '{def.Id}', {field}: {message}")
            {
                Ids = [def.TypeId.ToString(), def.Id.ToString(), field],
            });
    }
}
