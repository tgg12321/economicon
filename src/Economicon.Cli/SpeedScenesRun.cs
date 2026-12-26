// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// <c>econ bench speed-scenes</c>: the one command that measures every speed scene of the developer tools,
/// the sample game and the report flow (<see cref="SpeedScenes"/>). It measures nothing itself. It runs each
/// pass of the inventory as an <c>econ bench</c> of its own, reads the report that pass printed, and leaves a
/// result per scene saying whether every limit that scene names held.
/// </summary>
/// <remarks>
/// A scene that misses a limit, and a pass that could not be measured at all, leave the scenes after them
/// measured all the same: the command exists for one long window on the owner's PC, where stopping at the
/// first miss would cost every measurement behind it (work/tool-speed-scenes/goal.md, <c>One command runs
/// them all</c>). A pass is a process of its own for the same reason - a scene whose window, device or file
/// watcher fails takes only its own pass down - and because the scenes span two suites, which
/// <c>econ bench</c> builds one of per run. A name of this verb rather than a verb of its own, because what
/// it does is measure benchmark scenarios and judge them against this machine's baselines, which is this
/// verb's whole job; <see cref="PresentationAcceptance"/> is the other inventory that spans suites.
/// </remarks>
internal static class SpeedScenesRun
{
    /// <summary>The name that runs it: <c>econ bench speed-scenes</c>.</summary>
    public const string Name = "speed-scenes";

    /// <summary>
    /// How long one pass may take before its child is stopped and the run goes on to the next pass. The
    /// longest pass of the inventory draws over 10,000 frames for each of seven scenes, one of which first
    /// records 10,000 ticks of the engine's heaviest world, and each of those scenes measured in about a
    /// minute on the owner's PC (work/tool-speed-scenes/progress.md, T7). Two hours is far past the whole
    /// pass and is only reached by one that has stopped getting anywhere, which the run then reports as a
    /// pass it could not measure rather than waiting on for good.
    /// </summary>
    private static readonly TimeSpan PassTimeout = TimeSpan.FromHours(2);

    /// <summary>Runs the inventory on the words after the suite's name.</summary>
    public static int Run(string[] afterTheSuite, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(afterTheSuite);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        if (TheLine(afterTheSuite, error) is not { } asked)
        {
            return ExitCode.UsageError;
        }

        if (EconLaunch.OfThisBuild() is not { } launch)
        {
            error.WriteLine(
                $"econ bench {Name} measures each pass in a process of its own and there is no assembly "
                + "beside this build to start one with. Run it from a build that has one. Nothing was "
                + "measured.");
            return ExitCode.EngineError;
        }

        // One JSON object cannot begin before the last pass has run, so --json writes the text nowhere and
        // prints the object at the end: standard output then holds exactly one object, as a pass's own does.
        // Without it the text is written as the run goes, so a window cut short has still said what it read.
        var text = asked.Json ? TextWriter.Null : output;
        var report = Measured(
            SpeedScenes.Passes, pass => MeasuredByAPassOfItsOwn(launch, pass, afterTheSuite), text);
        if (asked.Json)
        {
            output.WriteLine(JsonSerializer.Serialize(report, EconJsonContext.Default.ScenesReport));
        }
        else
        {
            text.WriteLine();
            text.WriteLine(
                FormattableString.Invariant(
                    $"{report.Scenes.Count} scenes: {report.Passed} held every limit, {report.Missed} missed one, {report.CouldNotBeMeasured} could not be measured."));
        }

        return report.TheExitCode;
    }

    /// <summary>
    /// Measures <paramref name="passes"/> one after another and answers what every scene of them left, each
    /// scene's result written to <paramref name="text"/> as it is read.
    /// </summary>
    /// <param name="passes">The passes to measure, in the order they are measured.</param>
    /// <param name="measure">
    /// How one pass is measured and what it printed. The run hands in a pass of a process of its own; a test
    /// hands in short versions of the pass's own scenes (<c>SpeedScenesTests</c>).
    /// </param>
    /// <param name="text">Where each scene's result is written as it is read.</param>
    internal static ScenesReport Measured(
        IReadOnlyList<SpeedScenePass> passes, Func<SpeedScenePass, Printed> measure, TextWriter text)
    {
        ArgumentNullException.ThrowIfNull(passes);
        ArgumentNullException.ThrowIfNull(measure);
        ArgumentNullException.ThrowIfNull(text);

        var results = new List<SceneResult>();
        foreach (var pass in passes)
        {
            text.WriteLine();
            text.WriteLine($"{pass.Suite}: {string.Join(", ", pass.Scenes)}");
            foreach (var result in ResultsOf(pass, measure(pass)))
            {
                results.Add(result);
                result.WriteTo(text);
            }
        }

        return ScenesReport.Of(results);
    }

    /// <summary>
    /// What the words after the suite's name asked for, or none when the run was told so on
    /// <paramref name="error"/>. The line is read here for what it would mean to a pass and handed to the
    /// passes as it was written: every option of this verb belongs to the pass that measures, so a word none
    /// of them knows is a usage error here rather than one every pass reports in turn.
    /// </summary>
    private static BenchOptions? TheLine(string[] afterTheSuite, TextWriter error)
    {
        if (BenchOptions.Of(Name, afterTheSuite) is not { } asked)
        {
            error.WriteLine(
                $"Usage: econ bench {Name} [--json] [--record] [--baselines <file>], and any other option "
                + $"econ bench takes for a pass of a suite. Got: econ bench {Name} "
                + string.Join(' ', afterTheSuite));
            return null;
        }

        // The two options that would leave the inventory short, or judge this build against another build
        // rather than against this machine's baselines: refused rather than quietly handed on, so a run that
        // measured fewer than every scene cannot be mistaken for this command's answer.
        var pointless = asked switch
        {
            { Only.Length: > 0 } => "--only",
            { Against: not null } => "--against",
            _ => null,
        };
        if (pointless is null)
        {
            return asked;
        }

        error.WriteLine(
            $"econ bench {Name} measures every scene of the inventory, each under the suite that declares "
            + $"it, so '{pointless}' says nothing here. Measure one scene under its own suite instead. "
            + "Nothing was measured.");
        return null;
    }

    // One pass in a process of its own, started the way this process was started: the launcher and
    // dotnet econ.dll measure differently, and every baseline of this machine was recorded through the
    // launcher (EconLaunch). Everything the child could fail to be is answered with as a pass that printed
    // nothing a run can read, so the passes after it are measured all the same: the child is this run's own
    // boundary, as a scenario's pass is econ bench's (.claude/rules/code-quality.md).
    private static Printed MeasuredByAPassOfItsOwn(
        EconLaunch launch, SpeedScenePass pass, string[] alsoAsked)
    {
        var child = launch.Starting([.. pass.BenchArguments(), .. alsoAsked]);
        try
        {
            return child.Run(PassTimeout);
        }
        catch (TimeoutException stuck)
        {
            return new Printed(ExitCode.EngineError, string.Empty, stuck.Message);
        }
        catch (InvalidOperationException cannotStart)
        {
            return new Printed(ExitCode.EngineError, string.Empty, cannotStart.Message);
        }
    }

    // What every scene of one pass left, read out of what the pass printed.
    private static List<SceneResult> ResultsOf(SpeedScenePass pass, Printed printed)
    {
        var results = new List<SceneResult>(pass.Scenes.Length);
        if (TheReportIn(printed) is not { } report)
        {
            var why = $"the pass of '{pass.Suite}' exited {printed.ExitCode} and left no report a run can "
                + $"read. It printed on {printed.OnBothStreams}";
            foreach (var scene in pass.Scenes)
            {
                results.Add(new SceneResult(scene, pass.Suite, Passed: false) { CouldNotBeMeasured = why });
            }

            return results;
        }

        foreach (var scene in pass.Scenes)
        {
            results.Add(ResultOf(pass, scene, report));
        }

        return results;
    }

    private static SceneResult ResultOf(SpeedScenePass pass, string scene, BenchReport report)
    {
        foreach (var measured in report.Scenarios)
        {
            if (string.Equals(measured.Scenario, scene, StringComparison.Ordinal))
            {
                return new SceneResult(scene, pass.Suite, measured.Passes) { Measured = measured };
            }
        }

        // The pass ran and reported scenes of its own, but not this one, which a suite that no longer
        // declares it would do. Said of this scene alone, because the rest of the pass was measured.
        return new SceneResult(scene, pass.Suite, Passed: false)
        {
            CouldNotBeMeasured = FormattableString.Invariant(
                $"the pass of '{pass.Suite}' reported {report.Scenarios.Count} scenarios and none of them was this scene. Does its suite still declare it?"),
        };
    }

    // The report the pass printed, or none when it printed nothing a run can read. 0 is a pass and 1 is a
    // scene failing its own check, which this run reads and reports per scene; any other code is a pass that
    // never got as far as measuring (design section 9).
    private static BenchReport? TheReportIn(Printed printed)
    {
        if (printed.ExitCode is not (ExitCode.Ok or ExitCode.ScenarioFailed)
            || printed.StandardOutput.AsSpan().IsWhiteSpace())
        {
            return null;
        }

        try
        {
            var report = JsonSerializer.Deserialize(printed.StandardOutput, EconJsonContext.Default.BenchReport);

            // A deserializer is not a validator: an object of another shape and the JSON null both come back
            // without a complaint and with nothing in them.
            return report?.Scenarios is null ? null : report;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
