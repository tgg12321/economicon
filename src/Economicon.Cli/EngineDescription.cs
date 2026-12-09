// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ info --json</c> prints. It holds nothing about the runtime, the machine or the time, so the
/// JIT and NativeAOT builds print the same bytes.
/// </summary>
internal sealed record EngineDescription(string Engine, int ContractVersion, IReadOnlyList<EngineAssembly> Assemblies)
{
    public static EngineDescription OfThisBuild() => new(
        EngineInfo.Name,
        EngineInfo.ContractVersion,
        [
            EngineAssembly.Holding(typeof(EngineInfo)),
            EngineAssembly.Holding(typeof(World)),
            EngineAssembly.Holding(typeof(Program)),
        ]);
}
