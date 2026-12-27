// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Audio;
using Economicon.Core;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ info --json</c> prints. It holds nothing about the runtime or the time, and of the machine
/// only the logical processors this run may use and the job threads <c>econ</c> hands a scheduler by default,
/// which both builds read alike on one machine: the JIT and NativeAOT builds print the same bytes there.
/// </summary>
internal sealed record EngineDescription(
    string Engine,
    int ContractVersion,
    int SimulationVersion,
    IReadOnlyList<EngineAssembly> Assemblies,
    int LogicalProcessors,
    int JobThreads)
{
    public static EngineDescription OfThisBuild() => new(
        EngineInfo.Name,
        EngineInfo.ContractVersion,
        EngineInfo.SimulationVersion,
        [
            EngineAssembly.Holding(typeof(EngineInfo)),
            EngineAssembly.Holding(typeof(World)),

            // Anchored on the key enumeration and not on the App: an enumeration's own code calls nothing,
            // where reading the App's SDL version would load SDL's native library to ask it.
            EngineAssembly.OfPresentationHolding(typeof(Key)),
            EngineAssembly.OfPresentationHolding(typeof(IFontFace)),

            // Anchored on where a scrubbed playback stands, a value with no code of its own, so naming the
            // tools opens no window and builds no screen. econ draws none of them; it names the assembly
            // because an agent asking what this build holds is told about the tools as about the interface
            // (work/m5-game-ui-tools/goal.md, *Done when*, "Visibility").
            EngineAssembly.OfPresentationHolding(typeof(ScrubbedPlayback)),
            EngineAssembly.OfPresentationHolding(typeof(GameHost)),

            // Anchored on the sound handle, a value with no code of its own, so naming the assembly starts
            // no mixer and opens no device.
            EngineAssembly.OfPresentationHolding(typeof(Voice)),

            // The program itself declares no public API: nothing compiles against econ, it is run.
            EngineAssembly.Holding(typeof(Program)) with { PublicApi = null },
        ],
        Environment.ProcessorCount,
        Cli.JobThreads.Default);
}
