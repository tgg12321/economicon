// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Platform;

namespace Economicon.UI;

/// <summary>
/// The one step from the logical units a layout is computed in to the pixels it is drawn at: the display's
/// scale times the player's multiplier, held as an exact ratio of whole numbers.
/// </summary>
/// <remarks>
/// <para>
/// The ratio is exact because a float is not: a display 4/3 of the way up reaches the engine as 1.3333334f,
/// and a layout that multiplied by that float would put an edge a pixel out somewhere down a long screen,
/// at a place that depends on how the machine rounds. Every conversion here is whole-number arithmetic, so
/// the same screen gives the same pixels on every machine.
/// </para>
/// <para>
/// Each absolute edge is rounded once and a size is the difference of two rounded edges, never a rounded
/// size. Two widgets that share a logical edge therefore share its pixel: neither a gap nor an overlap can
/// open between them, and a run of equal sizes neither loses nor gains a pixel as it goes. The same holds
/// for a table's column edges, which are converted by this same rule.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct UiScale
{
    /// <summary>
    /// The smallest and largest the player may scale the interface, as a percentage: the range the engine
    /// declares its own interface-scale setting with, so a value the player can choose is one this accepts.
    /// </summary>
    public const int SmallestPlayerMultiplier = EngineSettings.SmallestInterfaceScale;

    /// <inheritdoc cref="SmallestPlayerMultiplier"/>
    public const int LargestPlayerMultiplier = EngineSettings.LargestInterfaceScale;

    // The display scale arrives as a float and is turned into the ratio it meant. A denominator this size
    // holds every scale a display reports (4/3, 5/4, 7/4, 9/8 ...) with room to spare.
    private const int LargestDenominator = 1000;

    // No display reports anything near either end: these are only wide enough to keep the search below from
    // being handed a number it has no ratio for. Below the smallest there is no ratio this denominator can
    // hold, and above the largest the search would loop a long way through whole numbers.
    private const float SmallestDisplayScale = 1f / LargestDenominator;
    private const float LargestDisplayScale = 16f;

    private UiScale(int numerator, int denominator)
    {
        Numerator = numerator;
        Denominator = denominator;
    }

    /// <summary>The scale of a display that scales nothing and a player who asked for no change.</summary>
    public static UiScale One => new(1, 1);

    /// <summary>How many pixels the scale gives for <see cref="Denominator"/> logical units.</summary>
    public int Numerator { get; }

    /// <summary>How many logical units <see cref="Numerator"/> pixels are.</summary>
    public int Denominator { get; }

    /// <summary>Answers the scale of this ratio of pixels to logical units, in its lowest terms.</summary>
    public static UiScale OfRatio(int numerator, int denominator)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(numerator);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(denominator);

        var common = GreatestCommonDivisor(numerator, denominator);
        return new UiScale(numerator / common, denominator / common);
    }

    /// <summary>
    /// Answers the scale a display of this scale and a player multiplier of this percentage give together.
    /// </summary>
    /// <param name="displayScale">What the display reports, where 1 scales nothing.</param>
    /// <param name="playerMultiplierPercent">
    /// What the player asked for, as a percentage, between <see cref="SmallestPlayerMultiplier"/> and
    /// <see cref="LargestPlayerMultiplier"/>. A percentage and not a fraction so that it too is exact.
    /// </param>
    public static UiScale Of(float displayScale, int playerMultiplierPercent)
    {
        ThrowIfNoDisplayCouldHaveIt(displayScale);
        ThrowIfOutsideThePlayersRange(playerMultiplierPercent);

        var (numerator, denominator) = NearestRatio(displayScale);
        return OfRatio(numerator * playerMultiplierPercent, denominator * 100);
    }

    /// <summary>
    /// Answers the pixel this logical edge falls on, rounding half a pixel upwards on both sides of zero so
    /// that an edge scrolled above the screen and back lands where it left.
    /// </summary>
    public int PixelsOf(int logical)
    {
        // A whole number of pixels to the unit, which most displays have: nothing to round and nothing to divide.
        if (Denominator == 1)
        {
            return logical * Numerator;
        }

        ThrowIfNoFactoryBuiltIt();
        return (int)DMath.FloorDivide(((long)logical * Numerator) + (Denominator / 2), Denominator);
    }

    /// <summary>
    /// Answers this logical rectangle in pixels: each of its four edges rounded once, with its width and
    /// height taken from the rounded edges rather than rounded themselves.
    /// </summary>
    public LaidOutRect PixelsOf(LaidOutRect logical)
    {
        var left = PixelsOf(logical.X);
        var top = PixelsOf(logical.Y);
        return new LaidOutRect(
            left,
            top,
            PixelsOf(logical.X + logical.Width) - left,
            PixelsOf(logical.Y + logical.Height) - top);
    }

    /// <summary>
    /// Answers how far along a point this many pixels from somewhere stands, in logical units, rounding
    /// down. A distance and not a size: no pixels is no units, and a point left of or above whatever it is
    /// measured from is a negative number of units, which is how a pointer outside a widget reads.
    /// <see cref="LogicalOf"/> is the one to ask for a size instead, which must be a whole unit at least.
    /// </summary>
    public int LogicalAt(int pixels)
    {
        ThrowIfNoFactoryBuiltIt();
        return (int)DMath.FloorDivide((long)pixels * Denominator, Numerator);
    }

    /// <summary>
    /// Which pixel a position the window reported in its own units falls on. A window on a scaled display
    /// reports mouse positions in window units and is drawn in pixels, so a position is multiplied by the
    /// one over the other, and the pixel it is over is the one it falls inside: the result rounds down.
    /// This is the only place the engine turns a window unit into a pixel; everything laid out is in logical
    /// units, which <see cref="PixelsOf(int)"/> turns into pixels instead.
    /// </summary>
    public static int PixelInTheWindow(float position, int windowSize, int windowSizeInPixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSize);
        ArgumentOutOfRangeException.ThrowIfNegative(windowSizeInPixels);
        return (int)MathF.Floor(position * windowSizeInPixels / windowSize);
    }

    /// <summary>
    /// Answers how many whole logical units fit in this many pixels, rounding down so that a layout filling
    /// them never reaches past the target.
    /// </summary>
    public int LogicalOf(int pixels)
    {
        ThrowIfNoFactoryBuiltIt();

        var logical = DMath.FloorDivide((long)pixels * Denominator, Numerator);
        if (logical <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pixels),
                pixels,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "A target of {0} pixels is less than one logical unit at a scale of {1}/{2}.",
                    pixels,
                    Numerator,
                    Denominator));
        }

        return (int)logical;
    }

    /// <summary>
    /// Answers the ratio of whole numbers nearest to a float, which is the one the display meant: the float
    /// is a rounded 4/3 or 5/4 rather than a number of its own.
    /// </summary>
    /// <remarks>
    /// The continued fraction of the float, taken as far as <see cref="LargestDenominator"/> allows. Each
    /// step of a continued fraction is the best approximation there is for its denominator, so stopping at
    /// the last one that fits gives the nearest ratio with a denominator that small.
    /// </remarks>
    private static (int Numerator, int Denominator) NearestRatio(float displayScale)
    {
        long previousNumerator = 0;
        long previousDenominator = 1;
        long numerator = 1;
        long denominator = 0;
        double remaining = displayScale;

        while (true)
        {
            var whole = (long)remaining;
            var nextNumerator = (whole * numerator) + previousNumerator;
            var nextDenominator = (whole * denominator) + previousDenominator;
            if (nextDenominator > LargestDenominator)
            {
                break;
            }

            previousNumerator = numerator;
            previousDenominator = denominator;
            numerator = nextNumerator;
            denominator = nextDenominator;

            var fraction = remaining - whole;
            if (fraction <= 0)
            {
                break;
            }

            remaining = 1.0 / fraction;
        }

        return ((int)numerator, (int)denominator);
    }

    private static int GreatestCommonDivisor(int left, int right)
    {
        while (right != 0)
        {
            (left, right) = (right, left % right);
        }

        return left;
    }

    private static void ThrowIfNoDisplayCouldHaveIt(float displayScale)
    {
        if (!float.IsFinite(displayScale)
            || displayScale < SmallestDisplayScale
            || displayScale > LargestDisplayScale)
        {
            throw new ArgumentOutOfRangeException(
                nameof(displayScale),
                displayScale,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "A display scales by at least {0} and at most {1}.",
                    SmallestDisplayScale,
                    LargestDisplayScale));
        }
    }

    private static void ThrowIfOutsideThePlayersRange(int playerMultiplierPercent)
    {
        if (playerMultiplierPercent is < SmallestPlayerMultiplier or > LargestPlayerMultiplier)
        {
            throw new ArgumentOutOfRangeException(
                nameof(playerMultiplierPercent),
                playerMultiplierPercent,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The player scales the interface between {0} and {1} percent.",
                    SmallestPlayerMultiplier,
                    LargestPlayerMultiplier));
        }
    }

    private void ThrowIfNoFactoryBuiltIt()
    {
        if (Denominator == 0)
        {
            throw new InvalidOperationException(
                $"This scale has no ratio: build one with {nameof(OfRatio)}, {nameof(Of)} or {nameof(One)}.");
        }
    }
}
