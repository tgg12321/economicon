// SPDX-License-Identifier: AGPL-3.0-only

namespace TestMod.Presentation.Bench;

/// <summary>
/// econ's own command line with the stand-in presentation mod's drawn scene handed in: the caller that gives
/// <c>bench presentation-acceptance</c> its extra drawn scene, so the acceptance inventory runs the mod's
/// floor beside the engine's scenes and the heaviest world, and the mod's row holds a baseline of its own.
/// Until the mod loader exists (M6) a mod takes part this way - in-process, through the public contract -
/// and no engine file names a mod (work/m4-frame-bench/goal.md, "A presentation mod supplies its own
/// benchmark"). Every verb and option of econ works here; this program only adds the scene.
/// <c>dotnet TestMod.Presentation.Bench.dll bench presentation-acceptance --json</c> runs the whole
/// inventory, the mod's row last.
/// </summary>
/// <remarks>
/// It owns its main thread, which a test does not: macOS creates a GPU device only there, so a drawn scene
/// measured as a game runs it is measured from a program's own entry point (samples/SampleScene.Run).
/// </remarks>
internal static class Program
{
    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs one command line, writing to the given streams, and returns the code econ exits with.</summary>
    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        // The scene keeps what its pass made, so it lives as long as the command line that measures it;
        // nothing of it runs - no window, no device, no world - until a pass starts it.
        using var floor = new FloorBenchmark();

        return Economicon.Cli.Program.Run(args, output, error, TimeProvider.System, [floor.Scenario()]);
    }
}
