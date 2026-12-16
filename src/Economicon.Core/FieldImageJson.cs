// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;

namespace Economicon.Core;

/// <summary>
/// Writes the description of a field image as JSON, so whatever shows the picture can show its scale beside
/// it. Seven fields, in this order, two more before them for a picture of a store's column, and two more
/// after the range for a picture of decimal numbers:
/// <list type="bullet">
/// <item><description>
/// <c>store</c>, <c>column</c>: the <c>pack:name</c> of the store the grid was a column of, and which column
/// it was, numbered from 0. Both are left out for a picture of a plain grid of values, which came from no
/// store.
/// </description></item>
/// <item><description><c>width</c>, <c>height</c>: the image's size in pixels, one pixel a grid cell.</description></item>
/// <item><description>
/// <c>elementType</c>: <c>"long"</c> for a grid of whole numbers, <c>"Fixed64"</c> for a grid of
/// <see cref="Fixed64"/> values, <c>"double"</c> or <c>"float"</c> for a grid of decimal numbers of 64 or
/// 32 bits.
/// </description></item>
/// <item><description>
/// <c>minimum</c>, <c>maximum</c>: the lowest and highest value in the grid, which took the first and the
/// last of <c>stops</c>. Both are JSON numbers: for a grid of whole numbers the exact digits of the
/// <see cref="long"/>, and for a <see cref="Fixed64"/> grid the ten decimal places of
/// <see cref="Fixed64.ToString"/>, the fewest that tells two values apart. Neither goes through a
/// decimal number, and neither depends on the thread's culture. For a decimal grid they are the lowest and
/// highest of its finite cells as whoever drew it wrote them out
/// (<see cref="FieldImageDescription.MinimumText"/>), and both are <c>null</c> where no cell was finite and
/// the grid therefore has no range.
/// </description></item>
/// <item><description>
/// <c>notANumberCells</c>, <c>infiniteCells</c>: for a decimal grid alone, how many cells were no number at
/// all and how many were endless. Those cells took <see cref="FieldRamp.OffScale"/> rather than a colour of
/// the ramp and are not in the range above, so these counts say how much of the picture the scale does not
/// speak for. Left out for a grid whose cells the ramp can all colour.
/// </description></item>
/// <item><description><c>mapping</c>: the colour ramp's name, <see cref="FieldRamp.Name"/>.</description></item>
/// <item><description>
/// <c>stops</c>: the ramp's colour stops in order, lowest value's colour first, each as
/// <c>"#RRGGBB"</c> (<see cref="FieldRamp.Stops"/>). A value between two stops is the weighted average of
/// them, and when every value in the grid is the same, every pixel is the first stop
/// (<see cref="FieldRamp.ColourOf"/>).
/// </description></item>
/// </list>
/// </summary>
public static class FieldImageJson
{
    /// <summary>Writes <paramref name="description"/> as one JSON object to <paramref name="output"/>.</summary>
    /// <param name="description">The description of a rendered field image, from <see cref="FieldImage.Description"/>.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="description"/> names no colour mapping.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="description"/> names an element type that is not one of <see cref="FieldElementType"/>'s.
    /// </exception>
    public static void Write(FieldImageDescription description, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);

        // Both inputs are checked before a byte is written, so a description the writer cannot finish never
        // leaves half an object in the caller's stream. A default-constructed description is the one that
        // names no mapping; nothing in the engine produces it.
        if (description.Mapping is null)
        {
            throw new ArgumentException(
                "A field image description names the colour mapping it was drawn with, and this one has none.",
                nameof(description));
        }

        var elementType = TextOf(description.ElementType);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();

        // What the picture is of, before what it looks like: a reader who asked for a store's column is told
        // which one it got. The default ID is the one a plain grid carries, and names no store.
        if (description.Store != default)
        {
            writer.WriteString("store", description.Store.ToString());
            writer.WriteNumber("column", description.Column);
        }

        writer.WriteNumber("width", description.Width);
        writer.WriteNumber("height", description.Height);
        writer.WriteString("elementType", elementType);
        WriteRangeEnd(writer, "minimum", description.Minimum, description.MinimumText, description.ElementType);
        WriteRangeEnd(writer, "maximum", description.Maximum, description.MaximumText, description.ElementType);

        if (HoldsDecimalNumbers(description.ElementType))
        {
            writer.WriteNumber("notANumberCells", description.NotANumberCells);
            writer.WriteNumber("infiniteCells", description.InfiniteCells);
        }

        writer.WriteString("mapping", description.Mapping);
        writer.WriteStartArray("stops");
        foreach (var stop in description.Stops.Span)
        {
            writer.WriteStringValue(HexOf(stop));
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    // The JSON says "long", the name the number has for whoever reads the picture, where the enum member is
    // Whole because the naming rules keep a type name out of an identifier.
    private static string TextOf(FieldElementType elementType) => elementType switch
    {
        FieldElementType.Whole => "long",
        FieldElementType.Fixed64 => "Fixed64",
        FieldElementType.Binary64 => "double",
        FieldElementType.Binary32 => "float",
        _ => throw new ArgumentOutOfRangeException(
            nameof(elementType),
            elementType,
            string.Create(
                CultureInfo.InvariantCulture,
                $"A field image holds whole numbers, Fixed64 values or decimal numbers, and {(int)elementType} is none of them.")),
    };

    // A Fixed64's raw count of 2⁻³² steps means nothing to a reader, so its decimal text is written instead.
    // Raw, not as a string: ten decimal places are valid JSON number text, so both element types give the
    // same two fields the same JSON type, and no reader has to parse a number out of a string.
    private static void WriteRangeEnd(
        Utf8JsonWriter writer,
        string name,
        long raw,
        string? text,
        FieldElementType elementType)
    {
        if (HoldsDecimalNumbers(elementType))
        {
            // The bits of a decimal number say nothing to a reader, and a simulation assembly may neither do
            // arithmetic on one nor write one out, so the drawer's own text goes through as the number it is
            // (work/m2-tier-a-stores/progress.md, T6). Null where no cell was finite: the grid has a picture
            // but no range, and the reader is told so rather than handed a zero that no cell held.
            writer.WritePropertyName(name);
            if (text is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                writer.WriteRawValue(text);
            }

            return;
        }

        if (elementType == FieldElementType.Fixed64)
        {
            writer.WritePropertyName(name);
            writer.WriteRawValue(Fixed64.FromRaw(raw).ToString());
        }
        else
        {
            writer.WriteNumber(name, raw);
        }
    }

    private static bool HoldsDecimalNumbers(FieldElementType elementType) =>
        elementType is FieldElementType.Binary64 or FieldElementType.Binary32;

    private static string HexOf(FieldColour stop) =>
        string.Create(CultureInfo.InvariantCulture, $"#{stop.Red:X2}{stop.Green:X2}{stop.Blue:X2}");
}
