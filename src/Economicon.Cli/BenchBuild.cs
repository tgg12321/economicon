// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The build of <c>econ</c> a pass was measured on: the engine's contract and simulation versions, the
/// runtime that ran it, and whether its code was compiled ahead of time rather than by the just-in-time
/// compiler. Numbers measured on unlike builds are not comparable, and a report says which build each set
/// was measured on (work/m4-frame-bench/goal.md, <c>Visibility</c>). Nothing about the machine is here:
/// <see cref="Machine"/> carries that.
/// </summary>
/// <remarks>
/// There is no configuration here because there is only one a pass can run under: <c>econ bench</c> refuses
/// to measure an assembly the compiler did not optimise (<see cref="BenchmarkHost.UnoptimisedAssembly"/>).
/// </remarks>
internal sealed record BenchBuild(string Engine, int ContractVersion, int SimulationVersion, string Runtime, bool AheadOfTime)
{
    /// <summary>The build this process is.</summary>
    public static BenchBuild OfThisProcess() =>
        new(
            EngineInfo.Name,
            EngineInfo.ContractVersion,
            EngineInfo.SimulationVersion,
            RuntimeInformation.FrameworkDescription,
            !RuntimeFeature.IsDynamicCodeCompiled);
}
