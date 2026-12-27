// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.UI;
using SampleScreen.Presentation;

namespace SampleScreen.Run;

/// <summary>
/// What a command line asks a run of the sample screen for. There are three ways to run it and exactly one
/// is asked for: a picture written to <see cref="Capture"/>, a window, or a serve a control client drives
/// from <see cref="Control"/>. The window is hidden unless the line asks for it to be shown, because the
/// owner plays on the machine agents work on.
/// </summary>
/// <param name="Capture">The file the picture is written to, or null where no picture was asked for.</param>
/// <param name="Screen">The <c>pack:name</c> of the screen the run opens.</param>
/// <param name="Tick">The tick the run must show, at the earliest.</param>
/// <param name="Width">How wide the picture or the window is, in pixels.</param>
/// <param name="Height">How tall it is, in pixels.</param>
/// <param name="Frames">The fewest frames the run draws before it reports.</param>
/// <param name="Window">Whether the run opens a window rather than drawing offscreen.</param>
/// <param name="Show">Whether that window is shown and the run draws on until it is closed.</param>
/// <param name="Modded">Whether the sample's data mod is loaded over its base pack.</param>
/// <param name="Control">
/// The run folder a control client finds this run through, or null for no control at all: a served run draws
/// offscreen and goes on drawing and answering until a client stops it.
/// </param>
/// <param name="Content">
/// The folder of packs the run loads, or null for the one beside the program. A third-party pack reaches
/// this screen by being put in a folder of its own and named here, so no pack has to be written into the
/// sample's own folders to be drawn (work/m5-sample-screen/goal.md, <i>A data mod restyles and extends it</i>).
/// </param>
internal sealed record SampleScreenArguments(
    string? Capture,
    string Screen,
    long Tick,
    int Width,
    int Height,
    int Frames,
    bool Modded = false,
    bool Window = false,
    bool Show = false,
    string? Control = null,
    string? Content = null)
{
    /// <summary>The percentage a player who asked for no change leaves the interface at.</summary>
    public const int NoPlayerScaling = 100;

    /// <summary>
    /// The largest either part of <see cref="DisplayScale"/> may be, which is the finest ratio the engine
    /// reads a display's reported scale as. No display reports a ratio near it; the bound is what keeps the
    /// scale the player's percentage is applied to inside a whole number.
    /// </summary>
    public const int LargestScalePart = 1000;

    /// <summary>How the program is called, printed with every refusal.</summary>
    public const string Usage =
        "Usage: SampleScreen.Run (--window [--show] | --capture <file.png> | --control <run folder>)"
        + " [--screen <pack:name>] [--tick <whole number>] [--size <width>x<height>]"
        + " [--frames <whole number>] [--display-scale <whole number or numerator/denominator>]"
        + " [--player-scale <percentage>] [--variant base|modded] [--content <folder of packs>]"
        + " [--mod <pack folder>]... [--late-first-frame <milliseconds>]";

    /// <summary>
    /// What a display of this picture's size reports its own scale as, as an exact ratio. A ratio and not a
    /// float because the layout is exact whole-number arithmetic (<see cref="UiScale"/>): a display 4/3 of
    /// the way up reaches a game as 1.3333334f, which a command line cannot write back.
    /// </summary>
    public UiScale DisplayScale { get; init; } = UiScale.One;

    /// <summary>What the player asked the interface to be scaled by, as a percentage of its own size.</summary>
    public int PlayerScalePercent { get; init; } = NoPlayerScaling;

    /// <summary>
    /// The pack folders the line named with <c>--mod</c>, in the order it named them, which load after the
    /// sample's own packs. A mod reaches this screen by being named here: the sample knows no mod's folder,
    /// ID or code, so a mod that brings a screen of its own is loaded exactly as a player's own would be.
    /// </summary>
    public ImmutableArray<string> Mods { get; init; } = [];

    /// <summary>
    /// How long the run holds before it draws its first frame, which is how a machine that draws fast is run
    /// as a slow one: a cold machine's first frame costs a device, a pipeline and a page of glyphs, and the
    /// simulation must still be where the frames left it however long they were away. Zero for a run that
    /// draws as soon as it can, which is every run but one checking that hold.
    /// </summary>
    public TimeSpan LateFirstFrame { get; init; }

    /// <summary>
    /// The one scale a frame lays the screen out and draws it at: the display's times the player's, in its
    /// lowest terms. Exactly what a game's own frame works out from the window it drew into and the player's
    /// settings, which is why the two are asked for apart and used together.
    /// </summary>
    public UiScale Scale => UiScale.OfRatio(
        this.DisplayScale.Numerator * this.PlayerScalePercent,
        this.DisplayScale.Denominator * NoPlayerScaling);

    /// <summary>Which of the two sets of packs this run loaded, for the report and a picture's name.</summary>
    public string Variant =>
        this.Modded ? SampleScreenPacks.ModdedVariant : SampleScreenPacks.BaseVariant;

    /// <summary>The screen a run opens when the line does not name one: the sample's own.</summary>
    public const string DefaultScreen = SampleScreenPacks.MainScreenId;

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

    // Neither part of a scale's ratio is zero or negative. UiScale refuses those anyway, but with a message
    // about a ratio rather than about the option that was written wrong.
    private const int SmallestScalePart = 1;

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

        if (WhatTheOptionsTogetherGotWrong(arguments) is { } together)
        {
            error = $"{together} {Usage}";
            return null;
        }

        error = string.Empty;
        return arguments;
    }

    // What is wrong with a line whose every option was read, or null when the line asks for a run. Each of
    // these is about two options at once, so none of them can be judged while the line is still being read.
    private static string? WhatTheOptionsTogetherGotWrong(SampleScreenArguments arguments)
    {
        var ways = (arguments.Window ? 1 : 0)
            + (arguments.Capture is null ? 0 : 1)
            + (arguments.Control is null ? 0 : 1);
        if (ways != 1)
        {
            return "A run needs exactly one of --window, --capture <file.png> and --control <run folder>.";
        }

        if (arguments.Show && !arguments.Window)
        {
            return "--show asks for the window of a windowed run to be seen, so it needs --window.";
        }

        // A picture too small to hold one logical unit at the scale asked for has no screen to lay out at all.
        // Refused here because the layout itself would refuse it on the frame, where a refusal is a stack
        // trace rather than a message.
        var scale = arguments.Scale;
        if (scale.LogicalAt(arguments.Width) < 1 || scale.LogicalAt(arguments.Height) < 1)
        {
            return $"A picture of {arguments.Width}x{arguments.Height} pixels at a scale of "
                + $"{scale.Numerator}/{scale.Denominator} is less than one logical unit across.";
        }

        return null;
    }

    // What was wrong with one option and its value, or null when it was read into arguments. The way a run is
    // run is read here and the picture it draws below, because one switch over every option of the line is
    // more than this file is allowed to branch through at once.
    private static string? Read(string option, string value, ref SampleScreenArguments arguments)
    {
        switch (option)
        {
            case "--capture":
                arguments = arguments with { Capture = value };
                return null;
            case "--control":
                arguments = arguments with { Control = value };
                return null;
            case "--content":
                arguments = arguments with { Content = value };
                return null;
            case "--mod":
                arguments = arguments with { Mods = arguments.Mods.Add(value) };
                return null;
            case "--screen" when NamesAPackAndAName(value):
                arguments = arguments with { Screen = value };
                return null;
            case "--screen":
                return $"--screen needs a screen's <pack>:<name>. Got: '{value}'.";
            case "--variant" when value is SampleScreenPacks.BaseVariant or SampleScreenPacks.ModdedVariant:
                arguments = arguments with
                {
                    Modded = string.Equals(value, SampleScreenPacks.ModdedVariant, StringComparison.Ordinal),
                };
                return null;
            case "--variant":
                return $"--variant needs '{SampleScreenPacks.BaseVariant}' or "
                    + $"'{SampleScreenPacks.ModdedVariant}'. Got: '{value}'.";
            default:
                return ReadTheSpecification(option, value, ref arguments);
        }
    }

    // What the run draws, as against how it is run: the tick it must show, how many frames it draws, how big
    // the picture is and the two scales it is laid out at.
    private static string? ReadTheSpecification(
        string option, string value, ref SampleScreenArguments arguments)
    {
        switch (option)
        {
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
            case "--late-first-frame" when TryReadWholeNumber(value, out var late):
                arguments = arguments with { LateFirstFrame = TimeSpan.FromMilliseconds(late) };
                return null;
            case "--late-first-frame":
                return $"--late-first-frame needs a whole number of milliseconds of 0 or more. Got: '{value}'.";
            case "--size" when TryReadSize(value, out var width, out var height):
                arguments = arguments with { Width = width, Height = height };
                return null;
            case "--size":
                return $"--size needs <width>x<height>, each from {SmallestSide} to {LargestSide} pixels. Got: '{value}'.";
            case "--display-scale" when TryReadDisplayScale(value, out var display):
                arguments = arguments with { DisplayScale = display };
                return null;
            case "--display-scale":
                return "--display-scale needs a whole number or <numerator>/<denominator> of 1 or more, "
                    + $"each part at most {LargestScalePart}. Got: '{value}'.";
            case "--player-scale" when TryReadPlayerScale(value, out var percent):
                arguments = arguments with { PlayerScalePercent = percent };
                return null;
            case "--player-scale":
                return $"--player-scale needs a percentage from {UiScale.SmallestPlayerMultiplier} to "
                    + $"{UiScale.LargestPlayerMultiplier}. Got: '{value}'.";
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

    // A display's scale as "2" or "4/3", never below 1: no display scales a screen down. That floor, with the
    // floor under the player's own percentage, is what bounds the logical screen a run has to lay out.
    private static bool TryReadDisplayScale(string text, out UiScale scale)
    {
        scale = UiScale.One;
        var parts = text.Split('/');
        var denominator = SmallestScalePart;
        if (parts.Length > 2
            || !TryReadWholeNumber(parts[0], out var numerator, SmallestScalePart)
            || (parts.Length == 2 && !TryReadWholeNumber(parts[1], out denominator, SmallestScalePart))
            || numerator > LargestScalePart
            || denominator > LargestScalePart
            || numerator < denominator)
        {
            return false;
        }

        scale = UiScale.OfRatio(numerator, denominator);
        return true;
    }

    private static bool TryReadPlayerScale(string text, out int percent) =>
        TryReadWholeNumber(text, out percent, UiScale.SmallestPlayerMultiplier)
        && percent <= UiScale.LargestPlayerMultiplier;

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
