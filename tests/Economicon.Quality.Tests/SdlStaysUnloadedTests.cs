// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// econ brings presentation along for its presentation bench suite, and a verb that does not render still
/// starts no SDL: the native library is never loaded and SDL never runs (goal.md of
/// work/m4-platform-input, *Done when*, "Verbs that do not render start no SDL"). One process, in one test,
/// because what it reads is of the process and not of a call: SDL loaded by an earlier verb would still be
/// there for the next.
/// </summary>
// Nothing else in this assembly starts SDL, and this fixture runs beside no other, so what the process has
// loaded is this test's own doing. Of the slow tier: starting SDL and finding the machine's gamepads takes
// about a second (work/m4-platform-input/progress.md, T4).
[NonParallelizable]
[Category("Slow")]
public class SdlStaysUnloadedTests
{
    // Design section 9: 0 ok. The bench call below is only ever stopped, so it is held to no exact code.
    private const int Ok = 0;

    // What econ info --json says of the presentation assembly it names: no determinism tier, and
    // presentation (EngineDescription).
    private const string ThePresentationAssembly = """{"name":"Economicon.Platform","tier":null,"presentation":true}""";

    [Test]
    public void EconInfoAndEconBenchEngine_LoadNoSdl_WhereTheInputFrameScenarioLoadsIt()
    {
        Assert.That(WhateverNamesSdl(), Is.Empty, "something had started SDL before this test ran");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var info = Program.Run(["info", "--json"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(info, Is.EqualTo(Ok), error.ToString());

            // The managed assembly is loaded for its metadata, which is what naming it costs, and nothing of
            // SDL comes with it.
            Assert.That(output.ToString(), Does.Contain(ThePresentationAssembly));
            Assert.That(LoadedAssemblies(), Contains.Item("Economicon.Platform"));
            Assert.That(WhateverNamesSdl(), Is.Empty, "econ info --json loaded SDL");
        });

        BenchTheEnginesSuite(stoppedBy: ["--against", "HEAD", "--record"]);

        // And the frame of input, the one scenario that is to load SDL: the window it opens and the pad it
        // plugs in are SDL's, so starting the scenario is where the native library comes in.
        using var presentation = new PresentationSuite();
        var runFrame = presentation.Scenarios()[0].Start(TimeProvider.System);
        runFrame(0);

        Assert.That(WhateverNamesSdl(), Contains.Item("SDL3-CS"));
    }

    // econ bench engine, stopped by a pair of options that say nothing together, which is read after the
    // suite the command line named has been made and before anything is measured: everything on the way to
    // the pass is what could load SDL here, and the ticks of the whole pass are minutes of a measured
    // machine. The two options are refused in any build, where the pass itself would run in a Release one
    // and not in a Debug one. That the pass itself holds no scenario of presentation is the engine suite's
    // own test (PresentationSuiteTests.Scenarios_OfTheEnginesSuite_NameNoPresentationScenario).
    private static void BenchTheEnginesSuite(string[] stoppedBy)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run([.. new[] { "bench", EngineSuite.Name }, .. stoppedBy], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Not.EqualTo(Ok));
            Assert.That(error.ToString(), Does.Contain("Nothing was measured"));
            Assert.That(WhateverNamesSdl(), Is.Empty, "econ bench engine loaded SDL");
        });
    }

    // Whatever would name SDL in this process: the native modules the system lists for it, and the managed
    // binding assembly beside them. On Windows and Linux the runtime lists every loaded native library (on
    // Linux from the process's own mappings); on macOS it can only name the executable itself (dotnet/runtime,
    // ProcessManager.BSD.cs, GetModulesBsd: "We don't have a good way of getting all of the modules of the
    // particular process"), so there the loaded assembly is the whole of what says SDL came in. Either way,
    // nothing of SDL can run without the binding assembly.
    private static IReadOnlyList<string> WhateverNamesSdl() =>
        [
            .. Process.GetCurrentProcess().Modules.Cast<ProcessModule>()
                .Select(module => module.ModuleName)
                .Where(NamesSdl),
            .. LoadedAssemblies().Where(NamesSdl),
        ];

    private static IReadOnlyList<string> LoadedAssemblies() =>
        [.. AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name ?? string.Empty)];

    private static bool NamesSdl(string name) => name.Contains("SDL", StringComparison.OrdinalIgnoreCase);
}
