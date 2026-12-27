// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ scenes</c> leaves for one scene: the scene, the suite that declares it, whether every limit
/// it names held, and what its pass measured for it. One of these is written per scene into the folder the
/// run was given, and all of them are in the report the run prints.
/// </summary>
/// <param name="Scene">The scene's <c>pack:name</c>, as <c>econ bench</c> reports it.</param>
/// <param name="Suite">The suite whose pass measured it.</param>
/// <param name="Passed">
/// Whether every limit the scene names held: its own time budget, its bytes, whatever it is read against and
/// the baseline stored for this machine, which is the one failure a scene with no baseline yet reports
/// (<see cref="ScenarioJudgement"/>). False for a scene whose pass could not be measured at all.
/// </param>
internal sealed record SceneResult(string Scene, string Suite, bool Passed)
{
    /// <summary>
    /// What the pass measured for the scene, whole, as <c>econ bench --json</c> reports it: the times, the
    /// bytes, what failed, what the scene counted and what it produced. None when the pass could not be
    /// measured, or measured every other scene of it and not this one.
    /// </summary>
    public ScenarioReport? Measured { get; init; }

    /// <summary>
    /// Why nothing was measured for the scene, or null when something was: the pass did not start, did not
    /// end in the time it is given, exited with a code no measured pass leaves, printed no report, or left
    /// this scene out of the report it printed. The scenes of one pass share it, because what went wrong
    /// went wrong for the pass.
    /// </summary>
    public string? CouldNotBeMeasured { get; init; }

    /// <summary>
    /// Writes the scene's line of the text report: what it measured, or what it missed, or why it could not
    /// be measured. Written as each pass ends, so a run that is stopped halfway has still said what it read.
    /// </summary>
    public void WriteTo(TextWriter text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (CouldNotBeMeasured is { } why)
        {
            text.WriteLine($"{Scene}: not measured - {why}");
            return;
        }

        var measured = Measured!;
        var times = $"median {Microseconds(measured.MedianNanoseconds)}, 99th "
            + $"{Microseconds(measured.Percentile99Nanoseconds)}, most "
            + $"{Microseconds(measured.MaximumNanoseconds)}";
        var bytes = FormattableString.Invariant($"{measured.AllocatedBytes} bytes");
        text.WriteLine($"{Scene}: {times}, {bytes} - {(Passed ? "every limit held" : "missed a limit")}");
        foreach (var failure in measured.Failures)
        {
            text.WriteLine($"  {failure}");
        }
    }

    // The unit the text report reads these times in, as econ bench's own text report writes them.
    private static string Microseconds(long nanoseconds) =>
        FormattableString.Invariant($"{nanoseconds / 1_000.0:0.0} us");
}
