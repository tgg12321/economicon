// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace IdleGame.Soak;

/// <summary>
/// Plays the idle game for a long time and writes one line of JSON saying what each seed came to. It draws
/// nothing and listens for nothing, so it runs on a machine with no screen and costs a nightly job only the
/// ticks it plays. <c>dotnet run -c Release --project samples/IdleGame.Soak</c> plays the whole nightly soak;
/// <c>-- --seeds 3 --ticks 1000</c> plays one seed briefly.
/// </summary>
internal static class Program
{
    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>
    /// Runs one command line, writing to the given streams, and returns the code it exits with. A seed that
    /// broke a rule is named on the error stream as it finishes, so a job's log says which seed and tick to
    /// look at without waiting for the whole soak's report.
    /// </summary>
    /// <param name="args">The command line, as a soak reads it.</param>
    /// <param name="output">Where the report is written.</param>
    /// <param name="error">Where a refusal and each broken rule are written.</param>
    /// <param name="modules">
    /// The modules every seed's world is built with, or null for the game alone. A command line names pack
    /// folders and nothing else, so a pack that carries code cannot be soaked from one: its module has to
    /// arrive here, which is a seam only code holding the module itself can reach. The soak's own tests are
    /// that caller today, handing in the probe module they soak a world with to see a broken rule reported.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="args"/>, <paramref name="output"/> or <paramref name="error"/> is null.
    /// </exception>
    public static int Run(string[] args, TextWriter output, TextWriter error, IModule[]? modules = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (SoakArguments.Parse(args, out var refusal) is not { } arguments)
        {
            error.WriteLine(refusal);
            return ExitCode.UsageError;
        }

        // The top of the program, where a failure becomes a message and a code instead of a stack trace.
        try
        {
            var built = modules ?? [new IdleModule()];
            var content = GameContent.Of(built, [.. arguments.Mods]);
            var report = SoakRun.Play(arguments, content, built, row => Said(row, error));
            Report(report, arguments.Reports, output);
            Bundle(report, arguments.Reports, content, built, error);
            return report.Broke == 0 ? ExitCode.Ok : ExitCode.CheckFailed;
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.CheckFailed;
        }
        catch (WorldLoadException refused)
        {
            // A pack carrying code is the usual reason a soak's world cannot be built, and a modder reading
            // a job's log is the usual reader, so what was wrong is said rather than thrown.
            error.WriteLine($"The soak could not build the game's world: {refused.Message}");
            return ExitCode.CheckFailed;
        }
        catch (IOException unreadable)
        {
            error.WriteLine($"The soak could not read the game's content: {unreadable.Message}");
            return ExitCode.CheckFailed;
        }
    }

    // Where the report goes: into the folder a job named, or onto the output a developer started the soak
    // from. The folder is made rather than required, so a job needs no step of its own to make it, and a
    // seed that broke a rule leaves its failure bundle beside the report in that same folder.
    private static void Report(SoakReport report, string? folder, TextWriter output)
    {
        if (folder is null)
        {
            output.WriteLine(report.ToJson());
            return;
        }

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, SoakArguments.ReportFile), report.ToJson());
    }

    // The failure bundle of the first seed that broke a rule, in the folder the report went into. The first
    // and not every one of them: a soak carries on past a fault, and a shard whose every seed broke would
    // otherwise play each of them twice over. A soak with nowhere to write says so rather than leaving a
    // file in whatever folder it was started from.
    private static void Bundle(
        SoakReport report, string? folder, GameContent content, IModule[] modules, TextWriter error)
    {
        if (TheFirstBroken(report) is not { } broken)
        {
            return;
        }

        if (folder is null)
        {
            error.WriteLine(SoakFailureBundle.NoFolder);
            return;
        }

        SoakFailureBundle.Write(folder, content, modules, broken);
    }

    private static PlayedSeed? TheFirstBroken(SoakReport report)
    {
        foreach (var row in report.Played)
        {
            if (row.Broken is not null)
            {
                return row;
            }
        }

        return null;
    }

    // What a job's log is told as each seed finishes: nothing for a seed that played clean, and the seed,
    // the tick and the rule for one that did not.
    private static void Said(PlayedSeed row, TextWriter error)
    {
        if (row.Broken is { } broken)
        {
            error.WriteLine(
                FormattableString.Invariant(
                    $"Seed {row.Seed} played by the {row.Bot} bot broke the rule '{broken.Invariant}' on tick {broken.Tick}: {broken.Message}"));
        }
    }
}
