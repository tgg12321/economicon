// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Mercator.Content;
using Mercator.Core;

namespace Mercator.Host;

/// <summary>The recording settings a load's packs hold, by ID.</summary>
public sealed class PackRecordingSettings
{
    private readonly Dictionary<NamespacedId, RecordingSettings> _settings = [];

    /// <summary>The def type a game registers <see cref="RecordingDef"/> under.</summary>
    public static NamespacedId DefType => new("engine:recording");

    /// <summary>Checks and keeps a load's defs, replacing the last load's. A load with faults keeps none.</summary>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);
        _settings.Clear();
        foreach (var def in defs)
        {
            if (def.Value is not RecordingDef fields)
            {
                continue;
            }

            var settings = fields.Settings;
            if (settings.Fault is var (field, message))
            {
                faults.Add(new ContentError(
                    ContentErrorKind.WrongFieldType, ContentStage.Checks, def.WhereOf(field) ?? def.Where,
                    $"Recording '{def.Id}', {field}: {message}")
                {
                    Ids = [def.TypeId.ToString(), def.Id.ToString(), field],
                });
            }

            _settings.Add(def.Id, settings);
        }

        if (faults.Count != 0)
        {
            _settings.Clear();
        }
    }

    /// <summary>The settings to record with, or false when no pack holds the ID.</summary>
    public bool TryResolve(NamespacedId id, [NotNullWhen(true)] out RecordingSettings? settings) =>
        _settings.TryGetValue(id, out settings);
}
