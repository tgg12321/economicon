// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli.Tests;

/// <summary>
/// The rig the tests of `econ bench` measure on: a machine of their own, an optimised host that reads it, and
/// scenarios whose every tick takes an exact number of microseconds on the fake clock. Every number is then
/// the same on every machine and no committed baseline is read (work/m1-measurement/questions.md, A4).
/// </summary>
internal static class TestBench
{
    /// <summary>Every scenario below is this size, so a tick's index runs 0 .. WarmUp + Measured - 1.</summary>
    public const int WarmUpTicks = 10;

    public const int MeasuredTicks = 100;

    public const long LastTick = WarmUpTicks + MeasuredTicks - 1;

    /// <summary>Wide enough that only a test that means to break it does.</summary>
    public static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMicroseconds(200),
        Percentile99: TimeSpan.FromMicroseconds(400),
        Maximum: TimeSpan.FromMicroseconds(2_000));

    /// <summary>
    /// The identity a pass that was <em>asked</em> to measure a whole suite in one process stores and looks
    /// its rows up under (<see cref="BenchCommand.BesideTheRestOfItsSuite"/>). The tests of this verb hand
    /// their scenarios in by code, which no child of any build knows the names of, so they share a process
    /// because nothing could have isolated them and not because anything asked: their rows keep the plain
    /// identity, and this shape is reached only by a run told to share one
    /// (<c>BenchHandedInSuiteBaselineTests</c>).
    /// </summary>
    public const string BesideTheRestOfItsSuite = BenchCommand.BesideTheRestOfItsSuite;

    /// <summary>The machine these tests measure on, and store and look up their baselines under.</summary>
    public static readonly Machine Machine = new("Fake CPU 1 GHz", "x64", "linux", 4);

    /// <summary>
    /// The processors that machine's runs were allowed to use: all four of them, so the report's line is the
    /// same on every machine the tests run on (<see cref="AllowedProcessors"/>).
    /// </summary>
    public const string AllowedProcessors = "0-3 (mask 0xF)";

    /// <summary>
    /// An optimised host on that machine: the verb is handed a way to read its host, as the real program hands
    /// it <see cref="BenchmarkHost.OfThisProcess"/>.
    /// </summary>
    public static readonly Func<BenchmarkHost> Host =
        static () => new BenchmarkHost(Machine, AllowedProcessors, UnoptimisedAssembly: null);

    /// <summary>
    /// One <c>econ bench</c> on this rig: a fake clock the scenarios are built around, this machine's host,
    /// and what the verb wrote to each stream.
    /// </summary>
    public static (int ExitCode, string Output, string Error) Run(
        string[] arguments, Func<FakeClock, BenchmarkScenario[]> scenarios)
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(arguments, output, error, clock, Host, scenarios(clock));

        return (exitCode, output.ToString(), error.ToString());
    }

    /// <summary>
    /// 100 measured ticks of 50 microseconds: every number of this scenario is 50,000 ns. With
    /// <paramref name="produced"/> it also says what its pass produced, with <paramref name="counts"/>
    /// what it counted, with <paramref name="lastTickJson"/> what its last tick reported and with
    /// <paramref name="writePictures"/> what it does when asked for its pictures, as a scenario may.
    /// </summary>
    public static BenchmarkScenario FiftyMicrosecondTicks(
        FakeClock clock, string name, Func<string>? produced = null,
        Func<IReadOnlyDictionary<string, long>>? counts = null, Func<string>? lastTickJson = null,
        Action<string>? writePictures = null) =>
        ScenarioOf(clock, name, static _ => 50, produced, counts, lastTickJson, writePictures);

    /// <summary>
    /// 99 measured ticks of 10 microseconds and a last one of 100: the median and the 99th percentile are
    /// 10,000 ns and the maximum is 100,000 ns, so the three numbers are told apart in a report.
    /// </summary>
    public static BenchmarkScenario TenMicrosecondTicksAndOneLongOne(FakeClock clock, string name) =>
        ScenarioOf(clock, name, static tick => tick == LastTick ? 100 : 10);

    /// <summary>
    /// A scenario whose tick takes the microseconds <paramref name="microsecondsOfTick"/> gives for it. The
    /// clock is a microsecond later at each reading, so a tick that moves it on by one less than its length
    /// takes that length between the reading before it and the reading after it (ScenarioMeasurementTests).
    /// </summary>
    public static BenchmarkScenario ScenarioOf(
        FakeClock clock, string name, Func<long, long> microsecondsOfTick, Func<string>? produced = null,
        Func<IReadOnlyDictionary<string, long>>? counts = null, Func<string>? lastTickJson = null,
        Action<string>? writePictures = null) =>
        new(name, WarmUpTicks, MeasuredTicks, Budget, _ => tick => clock.Advance(microsecondsOfTick(tick) - 1))
        {
            Produced = produced,
            Counts = counts,
            LastTickJson = lastTickJson,
            WritePictures = writePictures,
        };
}
