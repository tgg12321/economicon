// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Render;

/// <summary>
/// One content load's mesh materials. Register in the module, pass Load to ContentLoad.Of.
/// Pack colours are straight RGBA bytes, opacity a number from zero to one.
/// </summary>
public sealed class PackMaterials
{
    private readonly EngineShaders _shaders = new();
    private readonly Dictionary<NamespacedId, MaterialDef> _defs = [];

    /// <summary>Register MaterialDef under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId DefType => new("engine:material");

    /// <summary>Validate the merged defs on the loading thread, retaining the field's last writer.</summary>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);
        _defs.Clear();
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

        if (material.Opacity.Raw < 0 || material.Opacity > Fixed64.One)
        {
            Report("opacity", "Expected a number from zero to one.");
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
                def.WhereOf(field) ?? def.Where, $"Material '{def.Id}', {field}: {message}")
            {
                Ids = [def.TypeId.ToString(), def.Id.ToString(), field],
            });
    }
}
