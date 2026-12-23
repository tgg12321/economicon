// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Mods;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ run --load</c> says of a save whose mod was rebuilt (work/m6-code-fingerprint/goal.md, "A
/// clear message when a mod's code changed since the save was made"): a mod rebuilt under the version it
/// already had is not a changed module, so the save loads, and the one thing a player cannot see for himself
/// is which pack's code moved. The mod is built twice under one assembly name, one module ID and one
/// version, and neither build is referenced for its types or lies beside the tests: nothing but the bytes a
/// pack carries tells the two apart, which is the shape <see cref="CodePackReplayTests"/> holds the replay
/// refusal to.
/// </summary>
public class CodePackSaveTests
{
    private const int Ok = 0;

    private const string OneThread = "1";

    private const string SaveFile = "state.esav";

    private const int Ticks = 2;

    /// <summary>The pack ID both builds are shipped under, named for the module's own namespace.</summary>
    private const string ThePack = "testrebuilt";

    /// <summary>The module the mod's assembly declares, which no catalog the engine ships has.</summary>
    private const string TheModulesId = "testrebuilt:count";

    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    /// <summary>
    /// The owner's own check: a save made on one build of a mod, loaded into a run of the other. It loads -
    /// the module list and the versions agree - and the run says which pack's code moved, naming the pack,
    /// the file the bytes came from and both builds' hashes. The bug this catches is a build that prints
    /// nothing at all there, which leaves a player running a rebuilt mod with no way to know it.
    /// </summary>
    [Test]
    public void Run_LoadingASaveMadeOnTheOtherBuildOfItsMod_SaysWhichPacksCodeChanged()
    {
        using var made = PackFolder.Create();
        using var loading = PackFolder.Create();
        var madeOn = made.PackCarrying(ThePack, TheBuild("one"));
        var otherBuild = loading.PackCarrying(ThePack, TheBuild("two"));
        var save = made.PathOf(SaveFile);
        TheRunOver(madeOn, "--save", save);

        var exitCode = TheRunOver(otherBuild, "--load", save);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode.Code, Is.EqualTo(Ok), exitCode.Error);
            Assert.That(
                exitCode.Output,
                Does.Contain(
                    $"The mod code changed since the save was made: {TheCodeOf(madeOn)} in the save, "
                    + $"{TheCodeOf(otherBuild)} in this run"),
                "the pack, the file and both builds' hashes");
        });
    }

    /// <summary>
    /// The same save loaded into a run of the build it was made on: the packs it was made with are reported
    /// as always, and nothing says the code changed. The bug this catches is a comparison that finds a
    /// difference where there is none - two loads of one file hashing differently, or a message written
    /// whenever a save carries code at all - which would cry wolf on every load.
    /// </summary>
    [Test]
    public void Run_LoadingASaveMadeOnTheBuildItIsRunningOn_SaysNothingAboutTheCode()
    {
        using var packs = PackFolder.Create();
        var pack = packs.PackCarrying(ThePack, TheBuild("one"));
        var save = packs.PathOf(SaveFile);
        TheRunOver(pack, "--save", save);

        var exitCode = TheRunOver(pack, "--load", save);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode.Code, Is.EqualTo(Ok), exitCode.Error);
            Assert.That(exitCode.Output, Does.Contain($"Save made with 1 pack: {ThePack} 1.0.0"));
            Assert.That(exitCode.Output, Does.Not.Contain("The mod code changed"));
        });
    }

    // The build of the mod the test's own build staged where only a pack can reach it: read as bytes, so
    // nothing of this assembly ever knows one of the mod's types.
    private static byte[] TheBuild(string which) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "rebuilds", which, "TestMod.Rebuilt.dll"));

    /// <summary>
    /// The code of this pack as a message about a save names it: the pack, the file and the hash of the
    /// bytes the loader would take them from, read through the same public calls a host loads code by.
    /// </summary>
    private static string TheCodeOf(string pack)
    {
        using var packs = PackSet.Open([pack]);
        var loaded = LoadedCode.Of(packs);
        Assert.That(loaded.Fingerprinted, Has.Length.EqualTo(1), "the pack carries the one assembly");
        var assembly = loaded.Fingerprinted[0];
        return FormattableString.Invariant(
            $"pack '{assembly.PackId}' file '{assembly.Path}' 0x{assembly.Hash:X16}");
    }

    /// <summary>
    /// A world of the module the pack's code brings, which registers nothing: the save proves the load and
    /// the message proves which bytes it was made on, and neither says anything about what a mod may do.
    /// </summary>
    private static string TheScenarioOver(string pack) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:a-rebuilt-mods-save",
          "packs": ["{{pack.Replace('\\', '/')}}"],
          "modules": [{ "id": "{{TheModulesId}}", "version": "1.0.0" }],
          "seed": 3,
          "ticks": {{Ticks}},
          "assertions": []
        }
        """;

    private (int Code, string Output, string Error) TheRunOver(string pack, params string[] more)
    {
        var scenario = _scenarios.Write(TheScenarioOver(pack));
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", scenario, "--runs", _runs.Path, "--threads", OneThread, .. more],
            written, problems, new FakeClock(Now), new ModuleCatalog());
        return (exitCode, written.ToString(), problems.ToString());
    }
}
