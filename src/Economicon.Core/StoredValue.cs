// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Economicon.Core;

/// <summary>
/// One value read out of a world's state, with what its eight bytes mean. This is the only printer the
/// engine writes a stored value through, so a scenario report, a state query and anything after them print
/// the same bytes as the same number, in text and in JSON alike.
/// </summary>
/// <remarks>
/// Every form is culture-invariant: a thread's culture never reaches a number the engine writes out.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StoredValue
{
    private readonly long _raw;

    // Set only for a decimal number, whose shortest exact text is worked out by the reader and not here: no
    // assembly of the lockstep tier may do decimal arithmetic (determinism rule, "Tier L").
    private readonly string? _text;

    private StoredValue(StoredValueKind kind, long raw, string? text = null)
    {
        Kind = kind;
        _raw = raw;
        _text = text;
    }

    /// <summary>What the value's eight bytes mean, and so how it prints.</summary>
    public StoredValueKind Kind { get; }

    /// <summary>A value held as a whole number.</summary>
    public static StoredValue OfAWholeNumber(long value) => new(StoredValueKind.WholeNumber, value);

    /// <summary>A value held as an unsigned 64-bit whole number.</summary>
    public static StoredValue OfAnUnsignedWholeNumber(ulong value) => new(StoredValueKind.UnsignedWholeNumber, (long)value);

    /// <summary>A value held as a <see cref="Fixed64"/>.</summary>
    public static StoredValue OfAnExactFraction(Fixed64 value) => new(StoredValueKind.ExactFraction, value.Raw);

    /// <summary>
    /// A value held in the IEEE 754 binary64 form, as its bits and the shortest text that reads back to
    /// exactly those bits. The reader formats the text, which is the only way out of a lockstep tier
    /// assembly: see <see cref="StoredValueKind.Binary64"/>.
    /// </summary>
    public static StoredValue OfAWiderDecimalNumber(long bits, string text) =>
        new(StoredValueKind.Binary64, bits, text);

    /// <summary>
    /// A value held in the IEEE 754 binary32 form, as its four bytes widened into eight and the shortest text
    /// that reads back to exactly those bits.
    /// </summary>
    public static StoredValue OfANarrowerDecimalNumber(int bits, string text) =>
        new(StoredValueKind.Binary32, bits, text);

    /// <summary>
    /// A reference to the content of the dense ID <paramref name="denseId"/>, which is negative when the
    /// reference points at no content.
    /// </summary>
    public static StoredValue OfAContentReference(int denseId) => new(StoredValueKind.ContentReference, denseId);

    /// <summary>
    /// A reference to the content named <paramref name="name"/>, which prints and compares as that
    /// <c>pack:name</c> rather than as a number: what a reader holding the table that maps a run's dense IDs
    /// back to names reads one out as, since the number alone means nothing outside that run (moddability
    /// rule, "Stable, namespaced identity").
    /// </summary>
    public static StoredValue OfTheContentNamed(NamespacedId name) =>
        new(StoredValueKind.ContentReference, raw: 0, name.ToString());

    /// <summary>A value held as the ID of an entity, which prints as the <c>slot#reuse</c> that names it.</summary>
    public static StoredValue OfAnEntity(EntityId value) =>
        new(StoredValueKind.EntityReference, (long)value.Bits);

    /// <summary>
    /// The kind as the name of the C# type a store of it holds, which is the name the engine already refuses
    /// a column by and the word a field image writes for its element type.
    /// </summary>
    /// <param name="kind">The kind to name.</param>
    /// <returns>The type name, for the text that says what a column or a field holds.</returns>
    /// <exception cref="ArgumentOutOfRangeException">No value is of that kind.</exception>
    public static string TextOf(StoredValueKind kind) => kind switch
    {
        StoredValueKind.WholeNumber => "long",
        StoredValueKind.UnsignedWholeNumber => "ulong",
        StoredValueKind.ExactFraction => "Fixed64",
        StoredValueKind.ContentReference => "ContentRef",
        StoredValueKind.EntityReference => "EntityId",
        StoredValueKind.Binary64 => "double",
        StoredValueKind.Binary32 => "float",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No value held in a world is of that kind."),
    };

    // The text a decimal number was handed is what it prints as; every other kind prints from its bits.
    public override string ToString() => _text ?? Kind switch
    {
        StoredValueKind.ExactFraction => Fixed64.FromRaw(_raw).ToString(),
        StoredValueKind.EntityReference => EntityId.FromBits((ulong)_raw).ToString(),
        StoredValueKind.UnsignedWholeNumber => ((ulong)_raw).ToString(CultureInfo.InvariantCulture),
        _ => _raw.ToString(CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// Writes the value as a JSON number, or as JSON text for an entity ID, with no property name before it.
    /// </summary>
    /// <param name="writer">The writer, positioned where a value may go.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is null.</exception>
    public void WriteTo(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        switch (Kind)
        {
            case StoredValueKind.UnsignedWholeNumber:
                writer.WriteNumberValue((ulong)_raw);
                break;
            case StoredValueKind.ExactFraction:
                // The digits of ToString as number text, not a double: a Fixed64 holds fractions no double can
                // round-trip, and ten decimal places are valid JSON number text (FieldImageJson does the same).
                writer.WriteRawValue(Fixed64.FromRaw(_raw).ToString(), skipInputValidation: true);
                break;
            case StoredValueKind.Binary64:
            case StoredValueKind.Binary32:
                WriteTheDecimalTo(writer, ToString());
                break;
            case StoredValueKind.EntityReference:
                // Two numbers in one, and the reuse counter is what tells the ID from the dead one before it:
                // the slot#reuse text is what a reader can compare and look an entity up by.
                writer.WriteStringValue(ToString());
                break;
            case StoredValueKind.ContentReference when _text is not null:
                // The pack:name the reader knew the number under: a dense ID is no use to anything reading
                // the JSON, and a name is what a mod, a save or another run can be matched against.
                writer.WriteStringValue(_text);
                break;
            default:
                writer.WriteNumberValue(_raw);
                break;
        }
    }

    /// <summary>Writes the value under the property <paramref name="name"/>, as <see cref="WriteTo(Utf8JsonWriter)"/> does.</summary>
    /// <param name="writer">The writer, positioned inside an object.</param>
    /// <param name="name">The property name to write the value under.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is null.</exception>
    public void WriteTo(Utf8JsonWriter writer, string name)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WritePropertyName(name);
        WriteTo(writer);
    }

    // JSON has no not-a-number and no infinity, and every exponent bit set is what marks those two: the text
    // goes out quoted so a reader can tell one from a number, and bare otherwise, because the shortest exact
    // text of a decimal number is JSON number text already (FieldImageJson writes a field's range the same way).
    // Reading the exponent is integer work, which is the only work on these bits the lockstep tier may do.
    private void WriteTheDecimalTo(Utf8JsonWriter writer, string text)
    {
        var exponent = Kind == StoredValueKind.Binary64 ? (_raw >>> 52) & 0x7FF : (_raw >>> 23) & 0xFF;
        var everyExponentBit = Kind == StoredValueKind.Binary64 ? 0x7FF : 0xFF;

        if (exponent == everyExponentBit)
        {
            writer.WriteStringValue(text);
        }
        else
        {
            writer.WriteRawValue(text, skipInputValidation: true);
        }
    }
}
