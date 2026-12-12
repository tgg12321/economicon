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

    private StoredValue(StoredValueKind kind, long raw)
    {
        Kind = kind;
        _raw = raw;
    }

    /// <summary>What the value's eight bytes mean, and so how it prints.</summary>
    public StoredValueKind Kind { get; }

    /// <summary>A value held as a whole number.</summary>
    public static StoredValue OfAWholeNumber(long value) => new(StoredValueKind.WholeNumber, value);

    /// <summary>A value held as a <see cref="Fixed64"/>.</summary>
    public static StoredValue OfAnExactFraction(Fixed64 value) => new(StoredValueKind.ExactFraction, value.Raw);

    /// <summary>
    /// A reference to the content of the dense ID <paramref name="denseId"/>, which is negative when the
    /// reference points at no content.
    /// </summary>
    public static StoredValue OfAContentReference(int denseId) => new(StoredValueKind.ContentReference, denseId);

    /// <summary>
    /// The value as text: the digits of a whole number or of a dense content ID, and the ten decimal places
    /// of <see cref="Fixed64.ToString"/> for an exact fraction.
    /// </summary>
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
        StoredValueKind.ExactFraction => "Fixed64",
        StoredValueKind.ContentReference => "ContentRef",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No value held in a world is of that kind."),
    };

    public override string ToString() => Kind == StoredValueKind.ExactFraction
        ? Fixed64.FromRaw(_raw).ToString()
        : _raw.ToString(CultureInfo.InvariantCulture);

    /// <summary>Writes the value as a JSON number, with no property name before it.</summary>
    /// <param name="writer">The writer, positioned where a value may go.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is null.</exception>
    public void WriteTo(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (Kind == StoredValueKind.ExactFraction)
        {
            // The digits of ToString as number text, not a double: a Fixed64 holds fractions no double can
            // round-trip, and ten decimal places are valid JSON number text (FieldImageJson does the same).
            writer.WriteRawValue(Fixed64.FromRaw(_raw).ToString(), skipInputValidation: true);
            return;
        }

        writer.WriteNumberValue(_raw);
    }

    /// <summary>Writes the value as a JSON number under the property <paramref name="name"/>.</summary>
    /// <param name="writer">The writer, positioned inside an object.</param>
    /// <param name="name">The property name to write the value under.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is null.</exception>
    public void WriteTo(Utf8JsonWriter writer, string name)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WritePropertyName(name);
        WriteTo(writer);
    }
}
