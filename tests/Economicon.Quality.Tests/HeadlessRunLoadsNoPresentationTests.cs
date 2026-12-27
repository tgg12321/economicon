// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A verb that neither draws nor reads a layout runs without the UI and without the developer tools: econ
/// ships both, and a headless run of a world must still leave both on disk (goal.md of
/// work/m5-game-ui-tools, *Done when*, item 1 - "the verbs that need neither running without them", and
/// work/m5-acceptance/acceptance.md, item 1). <see cref="PresentationArchitectureTests"/> reads the project
/// references, which says what a verb <em>can</em> reach; this reads what one actually loaded, which is the
/// only thing that says the loader never pulled either assembly in along the way.
/// </summary>
// Of the slow tier: loading econ into a context of its own and ticking a world through it takes about a
// second, which is no reading of this machine but the price of the context.
[Category("Slow")]
public class HeadlessRunLoadsNoPresentationTests
{
    // Design section 9: 0 ok.
    private const int Ok = 0;

    /// <summary>The engine's interface assembly and its developer tools, the two this verb must do without.</summary>
    private const string TheUi = "Economicon.UI";
    private const string TheDevelopmentTools = "Economicon.DevTools";

    /// <summary>
    /// The simulation assemblies the world's own ticks are in: a run that loaded neither of them would pass
    /// the reading below by having done nothing at all.
    /// </summary>
    private static readonly string[] TheSimulationsOwnAssemblies = ["Economicon.Core", "Economicon.Sim"];

    // The smallest world econ will run: one module, two ticks, and room for the entities that module makes.
    // The run writes its folder and its replay, so it reaches persistence and the report surface as any run
    // does, and nothing of it draws or reads a layout.
    private const string TwoTicksOfTheCoreLoadWorld = """
        {
          "formatVersion": 3,
          "name": "test:nothing-drawn",
          "modules": [{ "id": "engine:core-load", "version": "1.0.0" }],
          "seed": 5,
          "ticks": 2,
          "settings": { "maximumEntities": 10000, "workerThreads": 1 }
        }
        """;

    /// <summary>
    /// Declared, not suppressed: the verb runs out of a load context of its own, which is loading an assembly
    /// nothing references (<see cref="EconOfItsOwn"/>), and no test of this project is trimmed.
    /// </summary>
    [RequiresUnreferencedCode("Runs the verb out of a load context of its own.")]
    [Test]
    public void EconRun_OfAWorldThatNeitherDrawsNorReadsALayout_LoadsNeitherTheUiNorTheDevelopmentTools()
    {
        using var scratch = ScratchFolder.Create();
        var scenario = Path.Combine(scratch.Root, "nothing-drawn.json");
        File.WriteAllText(scenario, TwoTicksOfTheCoreLoadWorld);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var econ = new EconOfItsOwn();

        var exitCode = econ.Run(
            ["run", scenario, "--runs", Path.Combine(scratch.Root, "runs"), "--threads", "1", "--json"],
            output,
            error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error.ToString());
            Assert.That(econ.Loaded, Is.SupersetOf(TheSimulationsOwnAssemblies), "the world never ticked");
            Assert.That(econ.Loaded, Does.Not.Contain(TheUi), "a headless run loaded the UI");
            Assert.That(
                econ.Loaded, Does.Not.Contain(TheDevelopmentTools), "a headless run loaded the developer tools");
        });
    }
}
