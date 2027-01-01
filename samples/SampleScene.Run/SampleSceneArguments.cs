// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Mercator.Platform;

namespace SampleScene.Run;

/// <summary>
/// What a command line asks a run of the sample for. There are three ways to run it and exactly one is
/// asked for: a picture written to <see cref="Capture"/>, a window the owner watches, or a serve a control
/// client drives from <see cref="Control"/>, which shows its window only where the line also asked for one.
/// </summary>
/// <param name="Capture">The file the picture is written to, or null for a window or a serve.</param>
/// <param name="Seed">The world seed, so two runs of the same line draw the same scene.</param>
/// <param name="Tick">The tick the picture must show, at the earliest.</param>
/// <param name="Width">How wide the picture is, in pixels.</param>
/// <param name="Height">How tall the picture is, in pixels.</param>
/// <param name="Modded">Whether the sample's data mod is loaded over its base pack.</param>
/// <param name="Press">Whether the key the packs bind to the scene's recolour is pressed on the last frame.</param>
/// <param name="OpenTheTools">
/// Whether the key the tools' own pack binds is pressed, which opens the engine's development tools over the
/// scene and leaves them open. A release build of the program composes none, so a run of one that asks for
/// them reports that it holds none and draws the scene alone.
/// </param>
/// <param name="ModDevelopment">
/// Whether the run is in mod-development mode, which is what composes the engine's development tools and
/// will watch the unpacked packs for an edit. Off unless the line asks for it, so a run of a release build
/// is the game exactly as it ships (<see cref="ModDevelopmentMode"/>).
/// </param>
/// <param name="Control">
/// The run folder a control client finds this run through, or null for no control at all: nothing is
/// listened on, written or started unless the line names one.
/// </param>
/// <param name="Window">Whether the run's window is shown. A serve is hidden unless this was asked for.</param>
/// <param name="Reports">
/// The folder this run's crash reports go in, or null for no crash guard at all: a run that names none
/// reports nothing, notices nothing of the run before it and behaves exactly as it did before.
/// </param>
/// <param name="Crash">The kind of thread this run fails on purpose on, or null for a run that plays.</param>
/// <param name="Content">
/// The folder the run reads its packs out of, or null for the one the build left beside the program. A
/// modder's own copy of them goes here, so a run whose pack files are saved over leaves the program's own
/// content exactly as the build wrote it.
/// </param>
/// <param name="Sound">
/// Whether the run opens the machine's own sound device and plays what the packs hold. It is off unless the
/// line asks for it: a capture is made on build servers and on the owner's PC while he is listening to
/// something else, and neither should hear this program.
/// </param>
/// <param name="ReportAMoment">
/// The note a run types into the moment report's box, or null for a run that reports no moment of its own.
/// A run that names one presses the key the report's pack binds, types this and clicks the box's submit
/// control, which is the whole flow a player's own press takes; <see cref="Reports"/> is where the bundle
/// goes.
/// </param>
/// <param name="Scrub">
/// The run folder a scrubbing run records a run of its own into and then plays back, or null for a run that
/// plays a world of its own. The recording is written under that folder's own two names and opened on the
/// playback the host's simulation is, which the development tools' scrubber panel drives.
/// </param>
/// <param name="Record">The .mp4 to record the scene to, or null to record none.</param>
/// <param name="Seconds">How long that video plays.</param>
internal sealed record SampleSceneArguments(
    string? Capture,
    int Seed,
    long Tick,
    int Width,
    int Height,
    bool Modded,
    bool Press,
    bool OpenTheTools = false,
    bool ModDevelopment = false,
    string? Control = null,
    bool Window = false,
    string? Reports = null,
    string? Crash = null,
    string? Content = null,
    bool Sound = false,
    string? ReportAMoment = null,
    string? Scrub = null,
    string? Record = null,
    int Seconds = SampleSceneArguments.DefaultSeconds)
{
    /// <summary>How the program is called, printed with every refusal.</summary>
    public const string Usage =
        "Usage: SampleScene.Run (--window | --capture <file.png> | --record <file.mp4> [--seconds <whole number>]"
        + " | [--window] --control <run folder>)"
        + " [--seed <whole number>] [--tick <whole number>] [--size <width>x<height>]"
        + " [--variant base|modded] [--press] [--open-the-tools] [--sound]"
        + " [--mod-development [--scrub <run folder>]] [--content <folder>]"
        + " [--reports <folder> [--crash frame|simulation|job-worker] [--report-a-moment <note>]]";

    /// <summary>The seed a run takes when the line does not name one.</summary>
    public const int DefaultSeed = 1;

    public const int DefaultSeconds = 10;

    /// <summary>The smallest seed a run takes: a seed is a whole number and zero is one of them.</summary>
    public const int SmallestSeed = 0;

    /// <summary>How wide the picture is when the line does not name a size: the scene's box with room around it.</summary>
    public const int DefaultWidth = 256;

    /// <summary>How tall the picture is when the line does not name a size.</summary>
    public const int DefaultHeight = 128;

    /// <summary>The smallest picture a run draws: a test target may be tiny, but not empty.</summary>
    public const int SmallestSide = 1;

    /// <summary>
    /// The largest picture a run draws, in pixels on a side. Past the 2560x1440 the engine's frame budget is
    /// stated at, with room for a larger screen, and inside what every supported GPU takes as a texture.
    /// </summary>
    public const int LargestSide = 4096;

    /// <summary>The word that asks for the sample's data mod on top of its base pack.</summary>
    public const string ModdedVariant = "modded";

    /// <summary>The word that asks for the sample's base pack alone.</summary>
    public const string BaseVariant = "base";

    /// <summary>
    /// Reads one command line, or gives null and sets <paramref name="error"/> to a message naming the part
    /// that was wrong. <paramref name="error"/> is empty when a line was read.
    /// </summary>
    public static SampleSceneArguments? Parse(ReadOnlySpan<string> args, out string error)
    {
        var arguments = new SampleSceneArguments(
            Capture: null, DefaultSeed, Tick: 0, DefaultWidth, DefaultHeight, Modded: false, Press: false);
        while (args.Length > 0)
        {
            if (ReadSwitch(args[0], ref arguments))
            {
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

        if (WhatIsWrongWithTheWholeLine(arguments) is { } wrong)
        {
            error = $"{wrong} {Usage}";
            return null;
        }

        error = string.Empty;
        return arguments;
    }

    // What no single option can be wrong about: the ways of running the sample are one each, and two of the
    // options ask for input that cannot both reach the run.
    private static string? WhatIsWrongWithTheWholeLine(SampleSceneArguments arguments)
    {
        if (arguments.Record is not null)
        {
            return WhatIsWrongWithRecording(arguments);
        }

        // The open tools hold the whole keyboard, so the key the scene is bound to would never reach it and
        // the run would wait out its patience for a tick that was never scheduled.
        if (arguments.Press && arguments.OpenTheTools)
        {
            return "A run presses the scene's own key with --press or opens the tools with --open-the-tools, not both.";
        }

        // And for the same reason: the report's own key would never reach the report, so the run would draw
        // out its patience waiting for a bundle nothing began.
        if (arguments.ReportAMoment is not null && arguments.OpenTheTools)
        {
            return "A run reports a moment with --report-a-moment or opens the tools with --open-the-tools, not both.";
        }

        if (arguments.ReportAMoment is not null && arguments.Reports is null)
        {
            return "A run reports a moment only where --reports names where its report goes.";
        }

        if (WhatIsWrongWithScrubbing(arguments) is { } scrubbing)
        {
            return scrubbing;
        }

        if (arguments.Capture is not null && arguments.Control is not null)
        {
            return "A run writes a picture with --capture or serves control with --control, not both.";
        }

        // A served run has a window of its own, shown or hidden, so --window asks only whether it is seen.
        if (arguments.Control is null && arguments.Window == (arguments.Capture is not null))
        {
            return "A run needs exactly one of --window, --capture <file.png> and --record <file.mp4>.";
        }

        return arguments.Crash is not null && arguments.Reports is null
            ? "A run fails on purpose only where --reports names where its report goes."
            : null;
    }

    // What a line that asked to scrub a recording can be wrong about, and null for one that asked for none.
    private static string? WhatIsWrongWithRecording(SampleSceneArguments arguments)
    {
        var alone = new SampleSceneArguments(
            Capture: null, arguments.Seed, Tick: 0, arguments.Width, arguments.Height, arguments.Modded, Press: false)
        {
            Content = arguments.Content,
            Record = arguments.Record,
            Seconds = arguments.Seconds,
        };
        return arguments == alone
            ? null
            : "A run that records a video with --record takes --seconds, --seed, --size, --variant and --content alone.";
    }

    private static string? WhatIsWrongWithScrubbing(SampleSceneArguments arguments)
    {
        if (arguments.Scrub is null)
        {
            return null;
        }

        // The development tools are what mod-development mode composes, and their scrubber panel is the only
        // thing that takes a playback anywhere: a run that scrubbed without them could never be moved.
        if (!arguments.ModDevelopment)
        {
            return $"A run scrubs a recording with --scrub only in {ModDevelopmentMode.LaunchOption}, "
                + "which is what composes the tools whose panel drives it.";
        }

        // The rest are of a world the run plays itself: a playback plays the commands a recording logged and
        // holds no session of the run's own, so none of them has anything here to reach. A press would wait
        // out the run's patience for a tick that was never scheduled, the playback having refused its command.
        if (arguments.Press)
        {
            return "A run presses the scene's own key with --press or scrubs a recording with --scrub, "
                + "not both: a playback takes no command of its own.";
        }

        if (arguments.ReportAMoment is not null)
        {
            return "A run scrubs a recording with --scrub or reports a moment of its own with "
                + "--report-a-moment, not both.";
        }

        return arguments.Crash is not null
            ? "A run scrubs a recording with --scrub or fails on purpose with --crash, not both."
            : null;
    }

    /// <summary>The variant's own word, as the line names it, for a report a reader has to match to a run.</summary>
    public string Variant => this.Modded ? ModdedVariant : BaseVariant;

    // The options that carry no value of their own, each read into arguments. False when this is not one of them.
    private static bool ReadSwitch(string option, ref SampleSceneArguments arguments)
    {
        switch (option)
        {
            case "--window":
                arguments = arguments with { Window = true };
                return true;
            case "--press":
                arguments = arguments with { Press = true };
                return true;
            case "--open-the-tools":
                arguments = arguments with { OpenTheTools = true };
                return true;
            case ModDevelopmentMode.LaunchOption:
                arguments = arguments with { ModDevelopment = true };
                return true;
            case "--sound":
                arguments = arguments with { Sound = true };
                return true;
            default:
                return false;
        }
    }

    // What was wrong with one option and its value, or null when it was read into arguments. The options
    // whose value is a place on disk or words of the caller's own are read here, where there is nothing to be
    // wrong: a path is taken as it was written and whatever opens it says what is wrong with it.
    private static string? Read(string option, string value, ref SampleSceneArguments arguments)
    {
        switch (option)
        {
            case "--capture":
                arguments = arguments with { Capture = value };
                return null;
            case "--record":
                arguments = arguments with { Record = value };
                return null;
            case "--control":
                arguments = arguments with { Control = value };
                return null;
            case "--reports":
                arguments = arguments with { Reports = value };
                return null;
            case "--content":
                arguments = arguments with { Content = value };
                return null;
            case "--report-a-moment":
                arguments = arguments with { ReportAMoment = value };
                return null;
            case "--scrub":
                arguments = arguments with { Scrub = value };
                return null;
            default:
                return ReadANumberOrAWord(option, value, ref arguments);
        }
    }

    // The rest of them: an option whose value has to be a number, a size or one of a set of words, each
    // refused with what it does take where it is none of them.
    private static string? ReadANumberOrAWord(string option, string value, ref SampleSceneArguments arguments)
    {
        switch (option)
        {
            case "--crash" when CrashOnPurpose.TheKinds.Contains(value, StringComparer.Ordinal):
                arguments = arguments with { Crash = value };
                return null;
            case "--crash":
                return $"--crash needs one of {CrashOnPurpose.TheKindsInWords}. Got: '{value}'.";
            case "--seed" when TryReadWholeNumber(value, out var seed, SmallestSeed):
                arguments = arguments with { Seed = seed };
                return null;
            case "--seconds" when TryReadWholeNumber(value, out var seconds, smallest: 1):
                arguments = arguments with { Seconds = seconds };
                return null;
            case "--seconds":
                return $"--seconds needs a whole number of 1 or more. Got: '{value}'.";
            case "--seed":
                return $"--seed needs a whole number of 0 or more. Got: '{value}'.";
            case "--tick" when TryReadWholeNumber(value, out var tick):
                arguments = arguments with { Tick = tick };
                return null;
            case "--tick":
                return $"--tick needs a whole number of 0 or more. Got: '{value}'.";
            case "--size" when TryReadSize(value, out var width, out var height):
                arguments = arguments with { Width = width, Height = height };
                return null;
            case "--size":
                return $"--size needs <width>x<height>, each from {SmallestSide} to {LargestSide} pixels. Got: '{value}'.";
            case "--variant" when value is BaseVariant or ModdedVariant:
                arguments = arguments with { Modded = string.Equals(value, ModdedVariant, StringComparison.Ordinal) };
                return null;
            case "--variant":
                return $"--variant needs '{BaseVariant}' or '{ModdedVariant}'. Got: '{value}'.";
            default:
                return $"The option '{option}' is not one a run takes.";
        }
    }

    // An option's value and not the next option: a missing value would otherwise be read as one. A negative
    // number is a value, so that a run that asked for one is told the number is wrong, not that it gave none.
    private static bool IsAValue(string text) =>
        text.Length > 0 && (text[0] != '-' || (text.Length > 1 && char.IsAsciiDigit(text[1])));

    // Digits only: no sign, no spaces, no separators, so a negative or fractional number is refused here.
    private static bool TryReadWholeNumber(string text, out long number) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);

    // The same, where what is read has to fit the whole number a seed and a side of a picture are kept as.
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
