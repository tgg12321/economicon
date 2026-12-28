// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Mercator.Cli;
using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// econ brings presentation along for its presentation bench suite, and a verb that does not render still
/// starts no SDL: the native library is never loaded and SDL never runs (goal.md of
/// work/m4-platform-input, *Done when*, "Verbs that do not render start no SDL"). Checking a pack's screens is
/// such a verb and the one that reaches furthest into presentation: it loads the retained UI to read a layout
/// and still starts nothing of the window system (goal.md of work/m5-layout-files, *Visible*). One process, in
/// one test, because what it reads is of the process and not of a call: SDL loaded by an earlier verb would
/// still be there for the next.
/// </summary>
// Nothing else in this assembly starts SDL, and this fixture runs beside no other, so SDL in the process is
// this test's own doing. The engine's managed assemblies are another matter: other fixtures load them, so
// the one reading that needs them unloaded first takes it in a load context of its own (EconOfItsOwn). Of
// the slow tier: starting SDL and finding the machine's gamepads takes about a second
// (work/m4-platform-input/progress.md, T4).
[NonParallelizable]
[Category("Slow")]
public class SdlStaysUnloadedTests
{
    // Design section 9: 0 ok. The bench call below is only ever stopped, so it is held to no exact code.
    private const int Ok = 0;

    // What econ info --json says of the presentation assembly it names: no determinism tier, presentation,
    // and the files its public API is declared in (EngineDescription).
    private const string ThePresentationAssembly =
        """{"name":"Mercator.Platform","tier":null,"presentation":true,"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]}""";

    private const string AManifest = """
        {
          "id": "screens",
          "version": "1.0.0",
          "gameVersions": "(,)",
          "dependencies": []
        }
        """;

    private const string AScreenOfTwoWidgets = """
        [
          { "type": "engine:screen", "id": "screens:main" },
          { "type": "engine:widget", "id": "screens:body", "screen": "screens:main",
            "kind": "engine:column" },
          { "type": "engine:widget", "id": "screens:greeting", "screen": "screens:main",
            "kind": "engine:text", "holder": "screens:body", "text": "Trade" }
        ]
        """;

    // Declared, not suppressed: the screen check runs out of a load context of its own, which is loading an
    // assembly nothing references (EconOfItsOwn), and no test of this project is trimmed.
    [RequiresUnreferencedCode("Runs the screen check out of a load context of its own.")]
    [Test]
    public void EconInfoEconContentValidateAndEconBenchEngine_LoadNoSdl_WhereTheInputFrameScenarioLoadsIt()
    {
        Assert.That(WhateverNamesSdl(), Is.Empty, "something had started SDL before this test ran");

        // The screen check first, so that the retained UI being loaded afterwards is this verb's own doing
        // and nothing else's.
        ValidateAPackOfScreens();

        TheAcceptanceSuiteMadeAndDroppedWithoutAPass();

        using var output = new StringWriter();
        using var error = new StringWriter();

        var info = Program.Run(["info", "--json"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(info, Is.EqualTo(Ok), error.ToString());

            // The managed assembly is loaded for its metadata, which is what naming it costs, and nothing of
            // SDL comes with it.
            Assert.That(output.ToString(), Does.Contain(ThePresentationAssembly));
            Assert.That(LoadedAssemblies(), Contains.Item("Mercator.Platform"));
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

    // The presentation acceptance suite made and dropped without a pass, which is what a reader of its
    // inventory does with it: releasing a pass disposes whichever scene ran, and every drawn scene owns a GPU
    // device of its own, so the release path names SDL and the runtime loads the binding the moment it
    // compiles that path. A suite nothing ever drew on has no pass to release and never goes there
    // (PresentationSuite.Dispose).
    private static void TheAcceptanceSuiteMadeAndDroppedWithoutAPass()
    {
        using (var acceptance = new PresentationAcceptance())
        {
            Assert.That(acceptance.RequiredScenes, Is.Not.Empty, "the acceptance suite names its inventory");
        }

        Assert.That(WhateverNamesSdl(), Is.Empty, "making and dropping the acceptance suite loaded SDL");
    }

    // econ content validate over a pack whose one screen is a container holding a text widget: reading a
    // layout is what makes this verb load the retained UI, and nothing of it reaches a window. The verb runs
    // out of a load context of its own (EconOfItsOwn), so the assemblies it pulls in are this run of it and
    // nothing else: by the time a whole run of this assembly reaches this fixture, other fixtures have
    // loaded Mercator.UI into the default context, where no "not loaded before" reading is left to take.
    [RequiresUnreferencedCode("Runs the screen check out of a load context of its own.")]
    private static void ValidateAPackOfScreens()
    {
        var pack = Path.Combine(Path.GetTempPath(), $"mercator-screens-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(pack, "defs"));
        try
        {
            File.WriteAllText(Path.Combine(pack, "pack.json"), AManifest);
            File.WriteAllText(Path.Combine(pack, "defs", "screens.json"), AScreenOfTwoWidgets);
            using var output = new StringWriter();
            using var error = new StringWriter();
            var econ = new EconOfItsOwn();

            var exitCode = econ.Run(["content", "validate", pack, "--json"], output, error);

            Assert.Multiple(() =>
            {
                Assert.That(exitCode, Is.EqualTo(Ok), error.ToString());
                Assert.That(econ.Loaded, Contains.Item("Mercator.UI"));
                Assert.That(econ.Loaded.Where(NamesSdl), Is.Empty, "econ content validate loaded SDL");
                Assert.That(WhateverNamesSdl(), Is.Empty, "econ content validate loaded SDL");
            });
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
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
