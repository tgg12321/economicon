// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Content;
using Mercator.Core;

namespace Mercator.Render;

/// <summary>The bright scenes a load's packs hold, by ID.</summary>
public sealed class PackBrightScenes
{
    private readonly Dictionary<NamespacedId, BrightScene> _scenes = [];

    /// <summary>The def type a game registers <see cref="BrightSceneDef"/> under.</summary>
    public static NamespacedId DefType => new("engine:bright-scene");

    /// <summary>Checks and keeps a load's defs, replacing the last load's. A load with faults keeps none.</summary>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);
        _scenes.Clear();
        foreach (var def in defs)
        {
            if (def.Value is not BrightSceneDef fields)
            {
                continue;
            }

            var scene = new BrightScene(
                (float)fields.Exposure, (float)fields.BloomThreshold, (float)fields.BloomStrength, (float)fields.BloomWidth)
            {
                CoarseBloom = fields.CoarseBloom,
            };
            if (scene.Fault is var (field, message))
            {
                faults.Add(new ContentError(
                    ContentErrorKind.WrongFieldType, ContentStage.Checks, def.WhereOf(field) ?? def.Where,
                    $"Bright scene '{def.Id}', {field}: {message}")
                {
                    Ids = [def.TypeId.ToString(), def.Id.ToString(), field],
                });
            }

            _scenes.Add(def.Id, scene);
        }

        if (faults.Count != 0)
        {
            _scenes.Clear();
        }
    }

    /// <summary>The scene to hand <see cref="IRenderer.UseBrightScene"/>, or false when no pack holds the ID.</summary>
    public bool TryResolve(NamespacedId id, out BrightScene scene) => _scenes.TryGetValue(id, out scene);
}
