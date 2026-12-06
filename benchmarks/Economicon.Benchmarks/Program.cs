// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Benchmarks;

/// <summary>
/// Runs the <c>diag-load</c> scenario once, as goal m0-diagnostics states it (a new process, 10,000 ticks after
/// 100 warm-up ticks), and says what a tick cost. The budget is for a Release build on the owner's PC:
/// <c>dotnet run -c Release --project benchmarks/Economicon.Benchmarks</c>.
/// </summary>
public static class Program
{
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 10_000;

    // Exit codes, design section 9.
    private const int Ok = 0;
    private const int Failed = 1;

    public static int Main()
    {
        var cost = DiagLoadBenchmark.Run(WarmUpTicks, MeasuredTicks);

        Console.WriteLine($"diag-load, {MeasuredTicks} ticks after {WarmUpTicks} warm-up ticks");
        Console.WriteLine(cost.Describe());
        return cost.IsWithinBudget ? Ok : Failed;
    }
}
