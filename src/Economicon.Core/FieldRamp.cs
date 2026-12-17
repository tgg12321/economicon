// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Core;

/// <summary>
/// The one colour ramp field images are drawn with: nine stops of viridis, a published perceptually uniform
/// colormap (<see href="https://bids.github.io/colormap/">its authors' page</see>, dedicated CC0), sampled
/// from its 256-entry table at every 32nd entry and the last. In order, lowest value first:
/// <c>#440154</c>, <c>#472D7B</c>, <c>#3B528B</c>, <c>#2C728E</c>, <c>#21918C</c>, <c>#28AE80</c>,
/// <c>#5EC962</c>, <c>#ADDC30</c>, <c>#FDE725</c>. Dark blue-purple
/// <c>#440154</c> is the lowest value and bright yellow <c>#FDE725</c> the highest, with lightness rising all
/// the way, so a picture reads the same in greyscale and to colour-blind readers. It is a scale for data and
/// not a look for a game: nothing here is a number a game or a mod would tune.
/// </summary>
public static class FieldRamp
{
    /// <summary>The ramp's name, as the description of a field image reports it.</summary>
    public const string Name = "viridis-9";

    // How finely each of the eight segments between stops is divided. 255 steps a segment means the whole ramp
    // is 2,040 steps, and the mixing weights are over 255 too, so a step is one weight.
    private const int StepsPerSegment = 255;

    // The stops in order, lowest value first. An ImmutableArray because a static array's elements can be
    // changed through it, which ECON0102 reports: the stops are constants, and the wrapper is what says so.
    // An odd count is deliberate: the value halfway between the minimum and the maximum lands on the middle
    // stop.
    private static readonly ImmutableArray<FieldColour> StopTable =
    [
        new(68, 1, 84),
        new(71, 45, 123),
        new(59, 82, 139),
        new(44, 114, 142),
        new(33, 145, 140),
        new(40, 174, 128),
        new(94, 201, 98),
        new(173, 220, 48),
        new(253, 231, 37),
    ];

    /// <summary>The ramp's colour stops in order, from the lowest value's colour to the highest value's.</summary>
    public static ReadOnlySpan<FieldColour> Stops => StopTable.AsSpan();

    // The same stops as memory, which a description can hold: a struct cannot hold a span.
    internal static ReadOnlyMemory<FieldColour> StopMemory => StopTable.AsMemory();

    /// <summary>
    /// The colour of a cell the ramp has no place for: a decimal cell that is no number at all, or an endless
    /// one. White, because it is the one colour that is both far from every colour of the ramp (217 of 255 in
    /// red, green and blue together, against 82 for a mid grey) and brighter than the ramp's lightest stop, so
    /// an off-scale cell still stands out in greyscale and to a colour-blind reader, which the ramp's own
    /// lightness promises. Matplotlib colours such cells apart the same way (its <c>bad</c> colour), but
    /// defaults it to transparent, which a field image cannot be: its pixels are three bytes with no alpha.
    /// </summary>
    public static FieldColour OffScale => new(255, 255, 255);

    /// <summary>
    /// A description of a <paramref name="width"/> by <paramref name="height"/> field of
    /// <paramref name="elementType"/> drawn with this ramp, with an empty range for whoever draws it to fill
    /// in. For a caller that colours its own cells - a decimal field, whose arithmetic may not run in a
    /// simulation assembly - so that the ramp's name and stops have one source.
    /// </summary>
    public static FieldImageDescription DescriptionOf(int width, int height, FieldElementType elementType) =>
        new(width, height, elementType, Minimum: 0, Maximum: 0, Name, StopMemory);

    /// <summary>
    /// The colour the ramp gives <paramref name="value"/> on a scale running from
    /// <paramref name="minimum"/> to <paramref name="maximum"/>: the minimum is the first stop, the maximum
    /// the last, and a value between them is the weighted average of the two stops it falls between, computed
    /// in integers only and rounded half up. The value halfway between the minimum and the maximum is the
    /// middle stop <c>#21918C</c> exactly whenever their span is even or large, and within one step of it on a
    /// small odd span. When every value is the same (the minimum equals the maximum) the colour is the first
    /// stop. A value outside the scale takes the nearer end's colour.
    /// </summary>
    /// <param name="value">The value to colour; for a <see cref="Fixed64"/> field, its raw count of steps.</param>
    /// <param name="minimum">The lowest value of the scale.</param>
    /// <param name="maximum">The highest value of the scale, at least <paramref name="minimum"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is below <paramref name="minimum"/>.</exception>
    public static FieldColour ColourOf(long value, long minimum, long maximum)
    {
        if (maximum < minimum)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximum),
                maximum,
                FormattableString.Invariant(
                    $"A ramp runs upwards, and the maximum {maximum} is below the minimum {minimum}."));
        }

        // Both ends first: they are the two cases the arithmetic below cannot do (an equal minimum and maximum
        // would divide by zero) or need not do.
        if (value <= minimum)
        {
            return StopTable[0];
        }

        if (value >= maximum)
        {
            return StopTable[^1];
        }

        // The exact distances, which do not fit in a long over the whole long range: the wrap of each
        // unchecked subtraction is what makes the ulong difference exact.
        var span = unchecked((ulong)maximum - (ulong)minimum);
        var offset = unchecked((ulong)value - (ulong)minimum);

        // Where the value falls along the ramp, in steps, rounded half up. UInt128 is not a precaution: over a
        // span near the whole long range, offset x Scale wraps a ulong from an offset of 2^53 upward.
        var scale = (ulong)(StepsPerSegment * (StopTable.Length - 1));
        var step = (int)(((((UInt128)offset * scale) + (span / 2)) / span));

        var segment = step / StepsPerSegment;
        if (segment >= StopTable.Length - 1)
        {
            return StopTable[^1];
        }

        var weight = step - (segment * StepsPerSegment);
        var lower = StopTable[segment];
        var upper = StopTable[segment + 1];
        return new FieldColour(
            Mix(lower.Red, upper.Red, weight),
            Mix(lower.Green, upper.Green, weight),
            Mix(lower.Blue, upper.Blue, weight));
    }

    // A weighted average of two channels rounded half up, which gives the lower channel exactly at weight 0
    // and the upper exactly at weight 255.
    private static byte Mix(byte lower, byte upper, int weight) =>
        (byte)((((lower * (StepsPerSegment - weight)) + (upper * weight)) + (StepsPerSegment / 2)) / StepsPerSegment);
}
