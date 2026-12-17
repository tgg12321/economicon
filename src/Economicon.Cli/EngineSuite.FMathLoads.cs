// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

// The two scenarios that time the math library's own functions, decimal-math-double and
// decimal-math-float: what each pass made, how each is declared, what each function of a pass cost and
// how a pass starts. Apart from EngineSuite.cs, which holds the rest of the suite's scenarios, so neither
// file outgrows the length the guard scan allows.
public sealed partial class EngineSuite
{
    private FMathDoubleLoad? _fmathDouble;
    private FMathFloatLoad? _fmathFloat;

    /// <summary>
    /// The raw bits of every result the latest pass of <c>decimal-math-double</c> folded; zero until it has
    /// run. A tick's 110,000 calls are the pass's whole work, so the fold says which ticks really ran:
    /// nothing in the loops can be dropped while its sum is read here.
    /// </summary>
    public long FMathDoubleAccumulated => _fmathDouble?.Accumulated ?? 0;

    /// <summary>
    /// The same for <c>decimal-math-float</c>, whose tick makes 70,000 calls; zero until it has run.
    /// </summary>
    public long FMathFloatAccumulated => _fmathFloat?.Accumulated ?? 0;

    // The two scenarios, each made by a method of its own as the suite's newest ones are: the
    // per-function times and the fold take more lines than Scenarios() has room for.
    private BenchmarkScenario FMathDoubleScenario() =>
        new($"{Name}:decimal-math-double", FMathWarmUpTicks, FMathMeasuredTicks, FMathDoubleBudget, StartFMathDouble)
        {
            // The fold of the pass's results, in the same 16 hex digits rng-draws writes its own in: the
            // report then says which ticks really ran, and carries the one number a reader can compare
            // between two machines without running a test (goal.md, *Visibility*).
            Produced = () => FormattableString.Invariant($"0x{FMathDoubleAccumulated:X16}"),

            // And each function's own time beside the total, which is what the scenario is for: a reader sees
            // which of the eleven a tick is spent in (goal.md, *Visibility*).
            Systems = FMathDoubleFunctionTimes,
        };

    private BenchmarkScenario FMathFloatScenario() =>
        new($"{Name}:decimal-math-float", FMathWarmUpTicks, FMathMeasuredTicks, FMathFloatBudget, StartFMathFloat)
        {
            Produced = () => FormattableString.Invariant($"0x{FMathFloatAccumulated:X16}"),
            Systems = FMathFloatFunctionTimes,
        };

    // What each function of the latest pass cost per tick, and nothing before one has run: the scenario runs
    // no world, so its functions stand where a world scenario's systems do.
    private IReadOnlyList<ScenarioSystemTimes> FMathDoubleFunctionTimes() =>
        _fmathDouble?.FunctionTimes() ?? [];

    private IReadOnlyList<ScenarioSystemTimes> FMathFloatFunctionTimes() =>
        _fmathFloat?.FunctionTimes() ?? [];

    // A pass of its own for every start, as every other load of the suite has. The start is where the pass's
    // arguments are drawn, so a tick calls the functions and does nothing else, and it is handed the host's
    // clock: the load times each function itself, the report having one time a tick and these needing eleven.
    private Action<long> StartFMathDouble(TimeProvider time)
    {
        var load = new FMathDoubleLoad(
            time, FMathWarmUpTicks, FMathMeasuredTicks, FMathDoubleLoad.CallsPerFunctionPerTick);
        _fmathDouble = load;

        return load.RunTick;
    }

    private Action<long> StartFMathFloat(TimeProvider time)
    {
        var load = new FMathFloatLoad(
            time, FMathWarmUpTicks, FMathMeasuredTicks, FMathFloatLoad.CallsPerFunctionPerTick);
        _fmathFloat = load;

        return load.RunTick;
    }
}
