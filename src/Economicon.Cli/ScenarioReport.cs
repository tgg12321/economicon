// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.ObjectModel;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <see cref="BenchReport"/> says about one scenario of the pass: the numbers the text report prints for
/// it, whether it passed, what failed, the baseline it was read against and what it said about this pass,
/// which are none and nothing when this machine has no baseline for it yet, what <c>--record</c> stored
/// for it, which is none when nothing was recorded, what the pass produced, which is none when the
/// scenario says nothing beyond its times, what the scenario counted in the pass, each count a field of
/// its own under the scenario's name for it, which is none when it counts nothing, what each system of
/// the world it ran took, and that world's final state hash and each of its stores' last hash, in the order
/// the final state hash combines them in, which are all none when the scenario runs no world.
/// </summary>
internal sealed record ScenarioReport(
    string Scenario,
    bool Passes,
    long MedianNanoseconds,
    long Percentile99Nanoseconds,
    long MaximumNanoseconds,
    int Hitches,
    long AllocatedBytes,
    long BytesAllowed,
    ScenarioBaseline? Baseline,
    IReadOnlyList<string> Failures,
    IReadOnlyList<string> AgainstTheBaseline,
    RecordedRun? Recorded,
    string? Produced,
    IReadOnlyDictionary<string, long>? Counts,
    IReadOnlyList<SystemReport>? Systems,
    string? FinalStateHash,
    IReadOnlyList<StoreHashReport>? StoreHashes)
{
    /// <summary>
    /// The part of <see cref="AllocatedBytes"/> the thread that ran the measured ticks allocated itself, the
    /// rest being what the scenario counted on the threads it hands work to - loading, rasterizing, writing a
    /// snapshot. A drawn scenario that loads while it draws is judged on this number alone
    /// (<see cref="BenchmarkScenario.TickThreadMustAllocateNothing"/>), so it is reported apart from the
    /// total rather than read out of it.
    /// </summary>
    public long AllocatedOnTheTickThread { get; init; }

    /// <summary>
    /// What a nightly run found about the scenario's speed and does not fail on
    /// (<see cref="ScenarioJudgement.Notes"/>). Empty for every other run.
    /// </summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>
    /// The window the scenario was measured over and the policy it was judged by: its warm-up and measured
    /// tick counts, the budget each of its three times was held to, the identity a baseline for it is stored
    /// under on this machine, and whether a difference from that baseline fails the run. None where the
    /// report was not made from a scenario of this process (<see cref="BenchComparison"/>).
    /// </summary>
    public ScenarioJudged? Judged { get; init; }

    /// <summary>
    /// The parallel work the scenario says its tick does: the thread count, the chunk size and the chunk
    /// count. None when it says nothing about it.
    /// </summary>
    public ParallelWork? ParallelWork { get; init; }

    /// <summary>
    /// What the scenario's limit on its median was read against: the other scenario, its median, the ratio
    /// of the two and the most it may be. None when the scenario declares no such limit.
    /// </summary>
    public MedianLimitReading? MedianLimit { get; init; }

    /// <summary>
    /// What the scenario's tick cost over the tick of the scenario its allowance names: the difference in
    /// each of the three times and the most its median was allowed to add. None when it says nothing about
    /// another scenario, or that scenario did not run before it in this pass.
    /// </summary>
    public AddedCost? AddedCost { get; init; }

    /// <summary>
    /// What the pass's last measured tick reported about itself, as the scenario's own object: for a
    /// rendering scenario the frame report (<see cref="BenchmarkScenario.LastTickJson"/>). None when the
    /// scenario reports nothing about its last tick.
    /// </summary>
    public JsonElement? LastTick { get; init; }

    /// <summary>
    /// The full path of the picture the scenario saved of its last frame, which is there to open. None when
    /// the run asked for no pictures (<c>--pictures &lt;folder&gt;</c>) or the scenario draws nothing.
    /// </summary>
    public string? Picture { get; init; }

    /// <summary>
    /// The snapshots the scenario took while it ran, in the order it took them. None for a scenario that
    /// saves nothing.
    /// </summary>
    public IReadOnlyList<SaveReport>? Saves { get; init; }

    /// <summary>
    /// What the publications of the world the scenario ran cost it: what the copy took, what it handed over
    /// and how many times each side of the hand-over waited. None when the scenario's world has no
    /// publication, which is every scenario but <c>publish-load</c>.
    /// </summary>
    public PublicationReport? Publications { get; init; }

    /// <summary>
    /// The frames of the pass that went over the hitch threshold, each with the CPU zones its own frame
    /// closed. None for a scenario that draws nothing.
    /// </summary>
    public FrameHitchesReport? FrameHitches { get; init; }

    /// <summary>
    /// What the intervals between the pass's own frames' completions came to, beside the CPU times it was
    /// judged on. None for every pass but a nightly one, whose judged times are the CPU frames themselves
    /// (<see cref="GpuInclusiveFrames"/>).
    /// </summary>
    public GpuInclusiveFrames? GpuInclusiveFrames { get; init; }

    /// <summary>
    /// The process the scenario was measured in: <see cref="AProcessOfItsOwn"/> for a pass that held nothing
    /// of any other scenario, and <see cref="WithTheRestOfItsSuite"/> for one that shared its process with the
    /// rest of its suite, whose numbers carry whatever the scenarios before it left in the runtime
    /// (goal.md, <c>Done when</c>, item 2). None where nothing was measured at all, which a child that left
    /// no report says in the one reason it failed (<see cref="ScenarioPass"/>), and none where the report was
    /// not made from a scenario of this process (<see cref="BenchComparison"/>).
    /// </summary>
    public string? MeasuredIn { get; init; }

    /// <summary>
    /// What <see cref="MeasuredIn"/> says of a scenario measured on its own: a suite run starts one econ per
    /// scenario, and a run that selects exactly one scenario is the run such a child is.
    /// </summary>
    public const string AProcessOfItsOwn = "a process of its own";

    /// <summary>
    /// What <see cref="MeasuredIn"/> says of a scenario measured in the process the run was started in,
    /// beside the rest of its suite: a build that cannot start a child of itself, scenarios handed in by code,
    /// or a comparison of two builds.
    /// </summary>
    public const string WithTheRestOfItsSuite = "one process with the rest of its suite";

    /// <summary>
    /// As wide as the verdict a scenario's line starts with, so the reasons it failed sit under its name.
    /// <see cref="ScenarioComparison"/>'s lines start with the same verdict and are indented the same.
    /// </summary>
    internal const string ReasonIndent = "        ";

    public static ScenarioReport Of(
        ScenarioJudgement judgement, RecordedRun? recorded, string? produced = null,
        IReadOnlyDictionary<string, long>? counts = null, IReadOnlyList<SystemReport>? systems = null,
        ScenarioStateHashes? stateHashes = null) =>
        new(
            judgement.Scenario,
            judgement.Passes,
            judgement.Measurement.MedianNanoseconds,
            judgement.Measurement.Percentile99Nanoseconds,
            judgement.Measurement.MaximumNanoseconds,
            judgement.Measurement.Hitches,
            judgement.Measurement.AllocatedBytes,
            judgement.BytesAllowed,
            judgement.Baseline,
            judgement.Failures,
            judgement.AgainstTheBaseline,
            recorded,
            produced,
            counts is null ? null : ByName(counts),
            systems,
            stateHashes is null ? null : StoreHashReport.Text(stateHashes.Final),
            stateHashes is null ? null : StoreHashReport.Of(stateHashes.Stores))
        {
            AllocatedOnTheTickThread = judgement.Measurement.AllocatedOnTheTickThread,
            Notes = judgement.Notes,
            MedianLimit = judgement.MedianLimit,
            AddedCost = judgement.AddedCost,
            GpuInclusiveFrames = judgement.Measurement.GpuInclusive,
        };

    /// <summary>
    /// Writes the scenario's line of the text report and, under it, each reason it failed and what
    /// <c>--record</c> stored for it. <paramref name="recording"/> says whether the run was recording at all:
    /// a run that was not says nothing about recording.
    /// </summary>
    public void WriteTo(TextWriter output, bool recording)
    {
        ArgumentNullException.ThrowIfNull(output);

        WriteItsTimes(output);
        // A run that was recorded has one complaint, that this machine had no baseline for the scenario, and
        // the line below answers it: the advice to record it would be stale, and a run is never judged
        // against the baseline it recorded itself.
        if (Recorded is null)
        {
            foreach (var reason in Failures)
            {
                output.WriteLine(ReasonIndent + reason);
            }

            foreach (var note in Notes)
            {
                output.WriteLine($"{ReasonIndent}note, fails nothing: {note}");
            }
        }

        // Under the reasons, because the baseline is information and the reasons are the verdict. A run with
        // no baseline here has nothing to say against one.
        foreach (var difference in AgainstTheBaseline)
        {
            output.WriteLine(ReasonIndent + difference);
        }

        // The median as a share of the scenario its limit names, whether or not it is within the limit: the
        // ratio is what a reader of a parallel scenario came for.
        if (MedianLimit is { } limit)
        {
            output.WriteLine(ReasonIndent + limit.LineFor(Scenario, MedianNanoseconds));
        }

        // Beside the ratio, and for the same reader: what a pair of scenarios differs by is what the pair
        // was run for.
        if (AddedCost is { } added)
        {
            output.WriteLine(ReasonIndent + added.LineFor(Scenario));
        }

        WriteWhatThePassItselfSaid(output);
        WriteWhatItsWorldDid(output);
        WriteWhatRecordingDid(output, recording);
    }

    // What the pass said about itself rather than about a baseline, so a reader of the text report sees
    // exactly what the JSON carries: what it produced, what its last tick reported and what it counted.
    private void WriteWhatThePassItselfSaid(TextWriter output)
    {
        // First of them, because it qualifies every number on the line above: two rows measured different
        // ways are not comparable with each other, and only one of them is comparable with a baseline
        // recorded the same way (BenchCommand.BesideTheRestOfItsSuite).
        if (MeasuredIn is { } process)
        {
            output.WriteLine($"{ReasonIndent}measured in {process}");
        }

        if (Produced is { } made)
        {
            output.WriteLine($"{ReasonIndent}produced {made}");
        }

        // One line, as every line here is: a tick's report holds the fields the scenario declared and no
        // more, however long the pass or how large the world (.claude/rules/visibility.md, bounded output).
        if (LastTick is { } tick)
        {
            output.WriteLine($"{ReasonIndent}last tick {tick.GetRawText()}");
        }

        if (Picture is { } picture)
        {
            output.WriteLine($"{ReasonIndent}picture {picture}");
        }

        foreach (var (name, count) in Counts ?? ReadOnlyDictionary<string, long>.Empty)
        {
            output.WriteLine($"{ReasonIndent}counted {name} {count}");
        }

        // One bounded line however many frames went over: the zones themselves are in the JSON, and what the
        // text says is how many there were and how much of them was kept (.claude/rules/visibility.md).
        if (FrameHitches is { OverTheThreshold: > 0 } hitches)
        {
            output.WriteLine(ReasonIndent + TheFrameHitchLineOf(hitches));
        }

        // Beside the frame's own numbers, and said to be judged by nothing: a reader of a nightly run has to
        // see what the driver took as well as what the engine took (GpuInclusiveFrames).
        if (GpuInclusiveFrames is { } gpu)
        {
            output.WriteLine(ReasonIndent + gpu.TheLine());
        }
    }

    private static string TheFrameHitchLineOf(FrameHitchesReport hitches)
    {
        var zones = 0;
        foreach (var frame in hitches.Frames)
        {
            zones += frame.CpuZones.Count;
        }

        return $"frame hitches {hitches.OverTheThreshold} over {hitches.ThresholdNanoseconds} ns, "
            + $"{hitches.Captured} captured with {zones} zones, "
            + $"{hitches.OmittedCaptures} captures and {hitches.OmittedZones} zones omitted";
    }

    // The scenario's own line: its verdict, its times and its bytes.
    private void WriteItsTimes(TextWriter output) =>
        output.WriteLine(
            $"{(Passes ? "ok" : "FAILED"),-8}{Scenario}: median {MedianNanoseconds} ns, "
            + $"99th percentile {Percentile99Nanoseconds} ns, maximum {MaximumNanoseconds} ns, "
            + $"hitches {Hitches}, bytes {AllocatedBytes}"

            // Said only where there is an allowance to say: without this a reader of a scenario that
            // allocated could not tell a byte count the bench allowed from one that failed it, and every
            // other scenario's line is the line it always was.
            + (BytesAllowed == 0 ? string.Empty : $" of {BytesAllowed} allowed"));

    // What a scenario that ran a world says about it, each in one bounded line for a world of any size: the
    // JSON carries every system (progress.md, T8) and every store's hash.
    private void WriteWhatItsWorldDid(TextWriter output)
    {
        if (Systems is { Count: > 0 } systems)
        {
            output.WriteLine(ReasonIndent + SystemReport.TheLineOf(systems));
        }

        // Beside the systems, because the copy is one of them and its own numbers are what the frame's
        // budget is stated in (design section 4.2).
        if (Publications is { } publications)
        {
            output.WriteLine(ReasonIndent + publications.TheLine());
        }

        if (FinalStateHash is { } final)
        {
            output.WriteLine($"{ReasonIndent}final state hash {final}, stores {StoreHashes?.Count ?? 0}");
        }

        if (Saves is { Count: > 0 } saves)
        {
            output.WriteLine(ReasonIndent + SaveReport.TheLineOf(saves));
        }
    }

    // By name, whatever order the scenario's own dictionary keeps: two runs print the same report.
    private static SortedDictionary<string, long> ByName(IReadOnlyDictionary<string, long> counts)
    {
        var byName = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var (name, count) in counts)
        {
            byName.Add(name, count);
        }

        return byName;
    }

    // The last line of a scenario's report: what --record stored for it, how far it got, or why a run of it
    // could not become a baseline. A run that was not recording says nothing here.
    private void WriteWhatRecordingDid(TextWriter output, bool recording)
    {
        if (Recorded is { Baseline: { } written })
        {
            output.WriteLine(
                $"{ReasonIndent}recorded the baseline of {Scenario} from {Recorded.Run} runs: "
                + $"median {written.MedianNanoseconds} ns, 99th percentile {written.Percentile99Nanoseconds} ns, "
                + $"maximum {written.MaximumNanoseconds} ns. This run was not judged against it.");
        }
        else if (Recorded is { } run)
        {
            output.WriteLine(
                $"{ReasonIndent}recorded run {run.Run} of {run.OfRuns} of the baseline of {Scenario}; "
                + "this run was not judged against a baseline. Run --record again on a quiet machine.");
        }
        else if (recording && Baseline is null)
        {
            output.WriteLine(
                $"{ReasonIndent}not recorded: {Scenario} must be within its own budget and within the bytes "
                + "it is allowed before a run of it may become its baseline.");
        }
        else if (recording && !Passes)
        {
            // A failing run is never the one that refreshes a baseline, and a reader of a recording run is
            // told so rather than left to notice the absence: what it measured is above, as the evidence of
            // this run (work/m4-frame-bench/goal.md, "a baseline is never automatically refreshed after
            // failure").
            output.WriteLine(
                $"{ReasonIndent}not recorded: {Scenario} already has a baseline for this machine and this "
                + "shape, and a stored baseline is never written over - a failed run least of all. Its "
                + "numbers above stand as evidence of this run.");
        }
    }
}
