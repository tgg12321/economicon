// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The values one number field may hold: which of the engine's two exact numbers it is read as, and the
/// lowest and highest it accepts. A field refuses anything outside it and keeps what was typed, so the
/// player sees the number he wrote and is told it is not one the field takes.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct NumberRange
{
    /// <summary>
    /// The most characters the text of any value in any range takes: a fixed-point step's sign, ten whole
    /// digits, point and ten decimal places, which is longer than the twenty characters the lowest whole
    /// number takes.
    /// </summary>
    public const int LongestText = Fixed64.LongestText;

    private readonly long _lowest;
    private readonly long _highest;

    private NumberRange(NumberKind kind, long lowest, long highest)
    {
        Kind = kind;
        _lowest = lowest;
        _highest = highest;
    }

    /// <summary>Which of the engine's two exact numbers a field of this range is read as.</summary>
    public NumberKind Kind { get; }

    /// <summary>The whole numbers from <paramref name="lowest"/> to <paramref name="highest"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="highest"/> is under the lowest.</exception>
    public static NumberRange OfWholeNumbers(long lowest, long highest)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(highest, lowest);
        return new NumberRange(NumberKind.WholeNumber, lowest, highest);
    }

    /// <summary>The fixed-point steps from <paramref name="lowest"/> to <paramref name="highest"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="highest"/> is under the lowest.</exception>
    public static NumberRange OfSteps(Fixed64 lowest, Fixed64 highest)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(highest.Raw, lowest.Raw, nameof(highest));
        return new NumberRange(NumberKind.Step, lowest.Raw, highest.Raw);
    }

    // What the text reads as, as the long a whole number is or the step count a Fixed64 is, or why it is
    // refused. The grammar is the engine's own, the one content files are written in: NumberText reads every
    // digit over whole numbers, so the same text is the same value on every machine and in every language.
    internal NumberRefusal Read(ReadOnlySpan<char> text, out long value)
    {
        if (!TryRead(text, out value, out var fault))
        {
            return fault == NumberTextFault.OutOfRange
                ? NumberRefusal.PastWhatItsTypeHolds
                : NumberRefusal.NotANumber;
        }

        // A step's count of 2^-32 steps and a whole number are both counted by a long, and a long orders its
        // values the way both of them do, so one comparison holds the bounds of either kind.
        if (value < _lowest)
        {
            return NumberRefusal.BelowTheLowest;
        }

        return value > _highest ? NumberRefusal.AboveTheHighest : NumberRefusal.None;
    }

    // The plain text of a value of this range's kind, written to text, and how many characters it took.
    internal int Write(long value, Span<char> text)
    {
        if (Kind == NumberKind.WholeNumber)
        {
            _ = value.TryFormat(text, out var digits, default, CultureInfo.InvariantCulture);
            return digits;
        }

        // A step prints ten decimal places, the fewest that give every one of its values its own text. The
        // zeros a reader supplies anyway are dropped, so the field shows the number the way a person writes
        // it by hand and still reads back as the same value, as the canonical content form does.
        _ = Fixed64.FromRaw(value).TryFormat(text, out var written);
        var places = text[..written].TrimEnd('0');
        return places[^1] == '.' ? places.Length - 1 : places.Length;
    }

    // The text as the number of this range's kind, or why it is not one.
    private bool TryRead(ReadOnlySpan<char> text, out long value, out NumberTextFault fault)
    {
        // The reader is Core's, qualified because this assembly has a NumberText of its own: a delegate that
        // writes a number into a text, where Core's reads one out of it.
        if (Kind == NumberKind.WholeNumber)
        {
            return Core.NumberText.TryParseWhole(text, out value, out fault);
        }

        var read = Core.NumberText.TryParseFixed64(text, out var step, out fault);
        value = step.Raw;
        return read;
    }
}
