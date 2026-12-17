// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Benchmarks;

/// <summary>
/// Runs the <c>diag-load</c> scenario once, as goal m0-diagnostics states it (a new process, 10,000 ticks after
/// 100 warm-up ticks), and says what a tick cost. The budget is for a Release build on the owner's PC:
/// <c>dotnet run -c Release --project benchmarks/Economicon.Benchmarks</c>.
/// </summary>
public static class Program
{
    /// <summary>
    /// Runs it the way CI's NativeAOT job does, where only an allocated byte may fail the run. Shared runners
    /// are too noisy to judge a tick's time (work/build-modes/goal.md, outcome 5); the numbers are still printed.
    /// </summary>
    public const string AllocationOnlyFlag = "--allocation-only";

    /// <summary>
    /// Runs <see cref="SerializeLoadCheck"/> and not <c>diag-load</c>: the byte format's generated code, which
    /// CI's NativeAOT job runs in the native build beside the benchmark.
    /// </summary>
    public const string SerializeLoadFlag = "--serialize-load";

    /// <summary>
    /// Runs <see cref="FontLoadCheck"/> over the font file named after it, which CI's NativeAOT job runs in
    /// the native build beside the benchmark. The file is named and not found by a path of its own: the font
    /// the check reads is the repository's committed one, and a published binary stands outside the checkout.
    /// </summary>
    public const string FontLoadFlag = "--font-load";

    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 10_000;

    // Exit codes, design section 9.
    private const int Ok = 0;
    private const int Failed = 1;

    public static int Main(string[] args)
    {
        if (RunsTheSerializeLoadCheck(args))
        {
            return SerializeLoadCheck.Run(Console.Out, Console.Error);
        }

        if (FontFileToLoad(args) is { } font)
        {
            return FontLoadCheck.Run(font, Console.Out, Console.Error);
        }

        // Before the run, so a mistyped flag is said in a moment and not in a minute.
        var judgesTheTime = JudgesTheTime(args);
        var cost = DiagLoadBenchmark.Run(WarmUpTicks, MeasuredTicks);

        Console.WriteLine($"diag-load, {MeasuredTicks} ticks after {WarmUpTicks} warm-up ticks");
        Console.WriteLine(cost.Describe());
        return ExitCodeFor(cost, judgesTheTime);
    }

    /// <summary>Whether the run as asked for is the check of the byte format and not the benchmark.</summary>
    public static bool RunsTheSerializeLoadCheck(string[] args) => args is [SerializeLoadFlag];

    /// <summary>The font file the run as asked for draws from, or null when the run is not the font check.</summary>
    public static string? FontFileToLoad(string[] args) => args is [FontLoadFlag, var file] ? file : null;

    /// <summary>Whether the run as asked for judges a tick's time as well as what it allocated.</summary>
    public static bool JudgesTheTime(string[] args) => args switch
    {
        [] => true,
        [AllocationOnlyFlag] => false,
        _ => throw new ArgumentException(
            $"run it with no argument to judge the whole budget, with {AllocationOnlyFlag} to judge only what a tick allocated, with {SerializeLoadFlag} alone to check the byte format's generated code, or with {FontLoadFlag} and a font file to draw from it",
            nameof(args)),
    };

    /// <summary>
    /// What a finished run's exit code is. An allocated byte on the tick's thread fails either way; a tick
    /// over its time budget fails only a run that judges the time. A crash fails both, by the runtime's hand.
    /// </summary>
    public static int ExitCodeFor(DiagLoadCost cost, bool judgesTheTime) =>
        (judgesTheTime ? cost.IsWithinBudget : cost.ThreadBytes == 0) ? Ok : Failed;
}
