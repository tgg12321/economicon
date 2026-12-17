// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

public sealed partial record WorldSettingsDef
{
    /// <summary>
    /// Checks every world-settings def after patches and inheritance, reporting each invalid field at the
    /// place its final value was written. Attach as a <see cref="ContentCheck"/> to <see cref="ContentLoad.Of"/>.
    /// </summary>
    public static void Check(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);
        foreach (var def in defs)
        {
            if (def.Value is not WorldSettingsDef settings)
            {
                continue;
            }

            CheckField(def, "chunkSize", settings.ChunkSize, faults);
            CheckField(def, "storeHashInterval", settings.StoreHashInterval, faults);
            CheckField(def, "commandCapacity", settings.CommandCapacity, faults);
            CheckField(def, "commandPayloadByteCapacity", settings.CommandPayloadByteCapacity, faults);
            CheckField(def, "commandPayloadByteLimit", settings.CommandPayloadByteLimit, faults);
            CheckField(def, "eventCapacity", settings.EventCapacity, faults);
        }
    }

    // Separate range and minimum checks preserve the builder's existing refusal timing: its properties
    // must fit in 32 bits on assignment, while minimums are refused when Build is called.
    internal static string? RangeRefusalFor(long value) =>
        value is >= int.MinValue and <= int.MaxValue
            ? null
            : FormattableString.Invariant(
                $"A world setting cannot be {value}: none is larger than {int.MaxValue}.");

    internal static string? MinimumRefusalFor(long value, string field)
    {
        var minimum = field switch
        {
            "chunkSize" => 1,
            "storeHashInterval" => 1,
            _ => 0,
        };
        return value < minimum ? MinimumRefusalMessage(value, field) : null;
    }

    private static string? MinimumRefusalMessage(long value, string field) => field switch
    {
        "chunkSize" => FormattableString.Invariant(
            $"A world's chunk size must be 1 element or more, not {value}."),
        "storeHashInterval" => FormattableString.Invariant(
            $"A world must take a store's hash every 1 or more ticks, not {value}."),
        "eventCapacity" => FormattableString.Invariant(
            $"A world's tick cannot publish {value} events of one type."),
        "commandCapacity" => FormattableString.Invariant(
            $"A world's command queue cannot hold {value} commands."),
        "commandPayloadByteCapacity" => FormattableString.Invariant(
            $"A world's command queue cannot hold {value} payload bytes."),
        "commandPayloadByteLimit" => FormattableString.Invariant(
            $"A command's payload cannot be limited to {value} bytes."),
        _ => null,
    };

    private static void CheckField(BoundDef def, string field, long value, ICollection<ContentError> faults)
    {
        var reason = RangeRefusalFor(value) ?? MinimumRefusalFor(value, field);
        if (reason is not null)
        {
            faults.Add(new ContentError(
                ContentErrorKind.FieldOutOfRange, ContentStage.Checks, def.WhereOf(field) ?? def.Where,
                $"Def '{def.Id}', field '{field}': {reason}")
            {
                Ids = [def.Id.ToString(), field],
            });
        }
    }
}
