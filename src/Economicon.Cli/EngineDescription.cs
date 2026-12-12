// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ info --json</c> prints. It holds nothing about the runtime or the time, and of the machine
/// only the job threads <c>econ</c> hands a scheduler by default, which both builds read alike on one
/// machine: the JIT and NativeAOT builds print the same bytes there.
/// </summary>
internal sealed record EngineDescription(
    string Engine,
    int ContractVersion,
    int SimulationVersion,
    IReadOnlyList<EngineAssembly> Assemblies,
    int JobThreads)
{
    public static EngineDescription OfThisBuild() => new(
        EngineInfo.Name,
        EngineInfo.ContractVersion,
        EngineInfo.SimulationVersion,
        [
            EngineAssembly.Holding(typeof(EngineInfo)),
            EngineAssembly.Holding(typeof(World)),
            EngineAssembly.Holding(typeof(Program)),
        ],
        Cli.JobThreads.Default);
}
