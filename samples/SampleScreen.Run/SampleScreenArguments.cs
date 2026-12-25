// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace SampleScreen.Run;

/// <summary>
/// What a command line asks a run of the sample screen for. There are two ways to run it and exactly one is
/// asked for: a picture written to <see cref="Capture"/>, or a window. The window is hidden unless the line
/// asks for it to be shown, because the owner plays on the machine agents work on.
/// </summary>
/// <param name="Capture">The file the picture is written to, or null for a windowed run.</param>
/// <param name="Screen">The <c>pack:name</c> of the screen the run opens.</param>
/// <param name="Tick">The tick the run must show, at the earliest.</param>
/// <param name="Width">How wide the picture or the window is, in pixels.</param>
/// <param name="Height">How tall it is, in pixels.</param>
/// <param name="Frames">The fewest frames the run draws before it reports.</param>
/// <param name="Window">Whether the run opens a window rather than drawing offscreen.</param>
/// <param name="Show">Whether that window is shown and the run draws on until it is closed.</param>
internal sealed record SampleScreenArguments(
    string? Capture,
    string Screen,
    long Tick,
    int Width,
    int Height,
    int Frames,
    bool Window = false,
    bool Show = false)
{
    /// <summary>How the program is called, printed with every refusal.</summary>
    public const string Usage =
        "Usage: SampleScreen.Run (--window [--show] | --capture <file.png>)"
        + " [--screen <pack:name>] [--tick <whole number>] [--size <width>x<height>]"
        + " [--frames <whole number>]";

    /// <summary>The screen a run opens when the line does not name one: the sample's own.</summary>
    public const string DefaultScreen = "samplescreen:main";

    /// <summary>
    /// How wide the picture is when the line does not name a size, which is the size the screen's layout
    /// file is written in.
    /// </summary>
    public const int DefaultWidth = 1920;

    /// <summary>How tall it is when the line does not name a size.</summary>
    public const int DefaultHeight = 1080;

    /// <summary>
    /// The fewest frames a run draws before it reports; it draws on from there until the tick that was asked
    /// for has been published. More than one, so what a frame costs is read off a frame the renderer has
    /// warmed rather than off the first one it ever drew.
    /// </summary>
    public const int DefaultFrames = 4;

    /// <summary>The smallest picture a run draws: a test target may be tiny, but not empty.</summary>
    public const int SmallestSide = 1;

    /// <summary>
    /// The largest picture a run draws, in pixels on a side. Past the 2560x1440 the engine's frame budget is
    /// stated at, with room for a larger screen, and inside what every supported GPU takes as a texture.
    /// </summary>
    public const int LargestSide = 4096;

    /// <summary>
    /// Reads one command line, or gives null and sets <paramref name="error"/> to a message naming the part
    /// that was wrong. <paramref name="error"/> is empty when a line was read.
    /// </summary>
    public static SampleScreenArguments? Parse(ReadOnlySpan<string> args, out string error)
    {
        var arguments = new SampleScreenArguments(
            Capture: null, DefaultScreen, Tick: 0, DefaultWidth, DefaultHeight, DefaultFrames);
        while (args.Length > 0)
        {
            if (string.Equals(args[0], "--window", StringComparison.Ordinal))
            {
                arguments = arguments with { Window = true };
                args = args[1..];
                continue;
            }

            if (string.Equals(args[0], "--show", StringComparison.Ordinal))
            {
                arguments = arguments with { Show = true };
                args = args[1..];
                continue;
            }

            if (args.Length < 2 || !IsAValue(args[1]))
            {
                error = $"'{args[0]}' needs a value. {Usage}";
                return null;
            }

            if (Read(args[0], args[1], ref arguments) is { } refusal)
            {
                error = $"{refusal} {Usage}";
                return null;
            }

            args = args[2..];
        }

        if (arguments.Window == (arguments.Capture is not null))
        {
            error = $"A run needs exactly one of --window and --capture <file.png>. {Usage}";
            return null;
        }

        if (arguments.Show && !arguments.Window)
        {
            error = $"--show asks for the window of a windowed run to be seen, so it needs --window. {Usage}";
            return null;
        }

        error = string.Empty;
        return arguments;
    }

    // What was wrong with one option and its value, or null when it was read into arguments.
    private static string? Read(string option, string value, ref SampleScreenArguments arguments)
    {
        switch (option)
        {
            case "--capture":
                arguments = arguments with { Capture = value };
                return null;
            case "--screen" when NamesAPackAndAName(value):
                arguments = arguments with { Screen = value };
                return null;
            case "--screen":
                return $"--screen needs a screen's <pack>:<name>. Got: '{value}'.";
            case "--tick" when TryReadWholeNumber(value, out var tick):
                arguments = arguments with { Tick = tick };
                return null;
            case "--tick":
                return $"--tick needs a whole number of 0 or more. Got: '{value}'.";
            case "--frames" when TryReadWholeNumber(value, out var frames, smallest: 1):
                arguments = arguments with { Frames = frames };
                return null;
            case "--frames":
                return $"--frames needs a whole number of 1 or more. Got: '{value}'.";
            case "--size" when TryReadSize(value, out var width, out var height):
                arguments = arguments with { Width = width, Height = height };
                return null;
            case "--size":
                return $"--size needs <width>x<height>, each from {SmallestSide} to {LargestSide} pixels. Got: '{value}'.";
            default:
                return $"The option '{option}' is not one a run takes.";
        }
    }

    // An option's value and not the next option: a missing value would otherwise be read as one. A negative
    // number is a value, so that a run that asked for one is told the number is wrong, not that it gave none.
    private static bool IsAValue(string text) =>
        text.Length > 0 && (text[0] != '-' || (text.Length > 1 && char.IsAsciiDigit(text[1])));

    // A screen is named the way every other piece of content is, and the engine's own ID refuses the rest:
    // this only holds back a line with no colon in it, which would be read as a pack and no name at all.
    private static bool NamesAPackAndAName(string value) =>
        value.IndexOf(':', StringComparison.Ordinal) is > 0 and var colon && colon < value.Length - 1;

    // Digits only: no sign, no spaces, no separators, so a negative or fractional number is refused here.
    private static bool TryReadWholeNumber(string text, out long number) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);

    // The same, where what is read has to fit the whole number a side of a picture and a frame count are kept as.
    private static bool TryReadWholeNumber(string text, out int number, int smallest) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= smallest;

    private static bool TryReadSize(string size, out int width, out int height)
    {
        (width, height) = (0, 0);
        return size.Split('x') is [var first, var second]
            && TryReadWholeNumber(first, out width, SmallestSide)
            && TryReadWholeNumber(second, out height, SmallestSide)
            && width <= LargestSide
            && height <= LargestSide;
    }
}
