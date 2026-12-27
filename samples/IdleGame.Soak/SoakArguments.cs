// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

namespace IdleGame.Soak;

/// <summary>
/// What a command line asks a soak of the idle game for: which seeds it plays, how many ticks of each, with
/// which of the game's bots and over which packs. A soak that names nothing plays the nightly run, so the job
/// that runs it and a developer who wants to see one both say the same thing.
/// </summary>
/// <param name="FirstSeed">The first seed of the range, played before every seed after it.</param>
/// <param name="LastSeed">The last seed of the range, played after every seed before it.</param>
/// <param name="Ticks">How many ticks of the game each seed is played for.</param>
/// <param name="Bots">The bots each seed is played with, in the order the line named them.</param>
/// <param name="Reports">
/// The folder the soak writes what it found into, or null to write the report onto the output it was started
/// from. A nightly job names one so it has a folder to upload whether the soak passed or failed.
/// </param>
/// <param name="Mods">
/// The folders of the packs loaded over the game's own, in the order they load, or none for the game alone.
/// Named as the game's own program names them, so a pack a modder soaks is a pack they play.
/// </param>
internal sealed record SoakArguments(
    ulong FirstSeed,
    ulong LastSeed,
    long Ticks,
    ImmutableArray<string> Bots,
    string? Reports,
    ImmutableArray<string> Mods = default)
{
    /// <summary>
    /// The pack folders loaded over the game's own, in load order, empty for the game alone. Held as a
    /// property of its own so a line that named none reads as no mods rather than as an array nothing made.
    /// </summary>
    public ImmutableArray<string> Mods { get; init; } = Mods.IsDefault ? [] : Mods;

    /// <summary>How the program is called, printed with every refusal.</summary>
    public const string Usage =
        "Usage: IdleGame.Soak [--seeds <first>[-<last>]] [--ticks <whole number>]"
        + " [--bots <greedy|random>[,<greedy|random>]] [--reports <folder>] [--mod <pack folder>]...";

    /// <summary>
    /// What the report is called in the folder a soak was given. One name, so the step that prints the
    /// report and the job that uploads it find the same file whatever seeds the shard played.
    /// </summary>
    public const string ReportFile = "report.json";

    /// <summary>
    /// The first of the sixteen seeds the nightly soak plays, which is what a line naming no range asks for
    /// (work/m7-acceptance/questions.md, A1).
    /// </summary>
    public const ulong FirstSeedOfTheNightly = 0;

    /// <summary>The last of those sixteen seeds.</summary>
    public const ulong LastSeedOfTheNightly = 15;

    /// <summary>How many seeds the nightly soak plays.</summary>
    public const int SeedsOfTheNightly = (int)(LastSeedOfTheNightly - FirstSeedOfTheNightly + 1);

    /// <summary>
    /// How many ticks of the game the nightly soak plays each seed for: the million the epic asks for, read
    /// as the length of one run rather than as a total shared out between the seeds (A1).
    /// </summary>
    public const long TicksOfTheNightly = 1_000_000;

    /// <summary>The fewest ticks a soak plays: a seed whose world never ticked was never soaked.</summary>
    public const long FewestTicks = 1;

    /// <summary>
    /// The most seeds one soak plays. Each seed is a world of its own played for the whole tick count, so a
    /// range wider than any nightly shard would ask for is a mistyped number rather than a soak meant to run
    /// for weeks, and is refused rather than started.
    /// </summary>
    public const int MostSeeds = 1_024;

    /// <summary>
    /// Reads one command line, or gives null and sets <paramref name="error"/> to a message naming the part
    /// that was wrong. <paramref name="error"/> is empty when a line was read.
    /// </summary>
    public static SoakArguments? Parse(ReadOnlySpan<string> args, out string error)
    {
        var arguments = new SoakArguments(
            FirstSeedOfTheNightly, LastSeedOfTheNightly, TicksOfTheNightly, [.. SoakBots.All], Reports: null);
        while (args.Length > 0)
        {
            if (args.Length < 2)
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

        error = string.Empty;
        return arguments;
    }

    /// <summary>How many seeds the range holds.</summary>
    public int Seeds => (int)(this.LastSeed - this.FirstSeed + 1);

    // What was wrong with one option and its value, or null when it was read into arguments.
    private static string? Read(string option, string value, ref SoakArguments arguments) => option switch
    {
        "--seeds" => ReadTheSeeds(option, value, ref arguments),
        "--ticks" => ReadTheTicks(option, value, ref arguments),
        "--bots" => ReadTheBots(option, value, ref arguments),
        "--reports" => ReadTheReportsFolder(option, value, ref arguments),
        "--mod" => ReadAModsPackFolder(option, value, ref arguments),
        _ => $"The option '{option}' is not one a soak takes.",
    };

    // The range of seeds, written as one seed or as two with a dash between them. A seed is a whole number
    // of the size the engine's own seed is, so the largest there is may be named.
    private static string? ReadTheSeeds(string option, string value, ref SoakArguments arguments)
    {
        ulong first;
        ulong last;
        switch (value.Split('-'))
        {
            case [var only] when TryReadASeed(only, out first):
                last = first;
                break;
            case [var from, var to] when TryReadASeed(from, out first) && TryReadASeed(to, out last):
                break;
            default:
                return $"{option} needs a seed or a range of two, each a whole number. Got: '{value}'.";
        }

        if (last < first)
        {
            return $"{option} needs a range whose last seed is not before its first. Got: '{value}'.";
        }

        // Counted as a difference and not as a count, because the count of a range that runs from nought to
        // the largest seed there is would not fit the number holding it.
        if (last - first > MostSeeds - 1)
        {
            return $"{option} needs a range of at most {MostSeeds} seeds. Got: '{value}'.";
        }

        arguments = arguments with { FirstSeed = first, LastSeed = last };
        return null;
    }

    private static string? ReadTheTicks(string option, string value, ref SoakArguments arguments)
    {
        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || ticks < FewestTicks)
        {
            return $"{option} needs a whole number of {FewestTicks} or more. Got: '{value}'.";
        }

        arguments = arguments with { Ticks = ticks };
        return null;
    }

    // The bots each seed is played with, separated by commas. A bot named twice is refused rather than
    // played twice: a report with two rows for one seed and bot could not be read as one pass.
    private static string? ReadTheBots(string option, string value, ref SoakArguments arguments)
    {
        var named = value.Split(',');
        foreach (var bot in named)
        {
            if (!SoakBots.Ships(bot))
            {
                return $"{option} needs the bots '{SoakBots.Greedy}' and '{SoakBots.Random}'. Got: '{value}'.";
            }
        }

        if (named.Distinct(StringComparer.Ordinal).Count() != named.Length)
        {
            return $"{option} needs each bot named once. Got: '{value}'.";
        }

        arguments = arguments with { Bots = [.. named] };
        return null;
    }

    // The folder the soak writes into. A name of nothing but spaces is refused rather than taken for the
    // working folder: a job that wrote its report there would upload an empty folder and still be green.
    private static string? ReadTheReportsFolder(string option, string value, ref SoakArguments arguments)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return $"{option} needs a folder to write into. Got: '{value}'.";
        }

        arguments = arguments with { Reports = value };
        return null;
    }

    // A pack loaded over the game's own, named by its folder as the game's own program names one. The
    // option is repeatable: a line naming two packs loads both, in the order it named them. A folder that is
    // not there is refused here rather than at load, so a mistyped mod comes back as a line that was wrong
    // and not as a soak that could not build its world.
    private static string? ReadAModsPackFolder(string option, string value, ref SoakArguments arguments)
    {
        if (!Directory.Exists(value))
        {
            return $"{option} needs the folder of a pack that is there. Got: '{value}'.";
        }

        arguments = arguments with { Mods = arguments.Mods.Add(value) };
        return null;
    }

    // Digits only: no sign, no spaces, no separators, so a negative or fractional seed is refused here.
    private static bool TryReadASeed(string text, out ulong seed) =>
        ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out seed);
}
