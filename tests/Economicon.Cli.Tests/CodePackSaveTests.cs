// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Mods;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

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

        var run = TheRunOver(otherBuild, "--load", save);

        Assert.Multiple(() =>
        {
            Assert.That(run.Code, Is.EqualTo(Ok), run.Error);
            Assert.That(
                run.Output,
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

        var run = TheRunOver(pack, "--load", save);

        Assert.Multiple(() =>
        {
            Assert.That(run.Code, Is.EqualTo(Ok), run.Error);
            Assert.That(run.Output, Does.Contain($"Save made with 1 pack: {ThePack} 1.0.0"));
            Assert.That(run.Output, Does.Not.Contain("The mod code changed"));
        });
    }

    /// <summary>
    /// The same load read the way an agent reads it: the code the save was made with is a list of its own,
    /// paged and totalled as the packs it was made with are, and what moved is a field rather than a line of
    /// prose. The bug this catches is a <c>--json</c> answer that says nothing at all about the code, which
    /// leaves whatever reads the documented path unable to tell a rebuilt mod from its old build
    /// (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Run_LoadingASaveMadeOnTheOtherBuildOfItsMod_AsJson_CarriesTheSavesCodeAndWhatMoved()
    {
        using var made = PackFolder.Create();
        using var loading = PackFolder.Create();
        var madeOn = made.PackCarrying(ThePack, TheBuild("one"));
        var otherBuild = loading.PackCarrying(ThePack, TheBuild("two"));
        var save = made.PathOf(SaveFile);
        TheRunOver(madeOn, "--save", save);

        var run = TheRunOver(otherBuild, "--load", save, "--json");

        using var summary = JsonDocument.Parse(run.Output);
        var code = summary.RootElement.GetProperty("savedCode");
        var changed = summary.RootElement.GetProperty("codeChanged");
        Assert.Multiple(() =>
        {
            Assert.That(run.Code, Is.EqualTo(Ok), run.Error);
            Assert.That(code.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(code.GetProperty("skipped").GetInt32(), Is.EqualTo(0));
            Assert.That(TheOneFileOf(code), Is.EqualTo((ThePack, PackFolder.CodePath, TheHashOf(madeOn))));
            Assert.That(changed.GetProperty("what").GetString(), Is.EqualTo("the pack code"));
            Assert.That(changed.GetProperty("recorded").GetString(), Is.EqualTo(TheCodeOf(madeOn)));
            Assert.That(changed.GetProperty("here").GetString(), Is.EqualTo(TheCodeOf(otherBuild)));
        });
    }

    /// <summary>
    /// The same save loaded into a run of the build it was made on, as JSON: the code it was made with is
    /// there to read and nothing says it moved. The bug this catches is a verdict written whenever a save
    /// carries code at all, which would have every tool reading it report a rebuild on every load.
    /// </summary>
    [Test]
    public void Run_LoadingASaveMadeOnTheBuildItIsRunningOn_AsJson_CarriesThatCodeAndNoVerdict()
    {
        using var packs = PackFolder.Create();
        var pack = packs.PackCarrying(ThePack, TheBuild("one"));
        var save = packs.PathOf(SaveFile);
        TheRunOver(pack, "--save", save);

        var run = TheRunOver(pack, "--load", save, "--json");

        using var summary = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.Code, Is.EqualTo(Ok), run.Error);
            Assert.That(
                TheOneFileOf(summary.RootElement.GetProperty("savedCode")),
                Is.EqualTo((ThePack, PackFolder.CodePath, TheHashOf(pack))));
            Assert.That(
                summary.RootElement.GetProperty("codeChanged").ValueKind,
                Is.EqualTo(JsonValueKind.Null),
                "the save was made on the build it is running on");
        });
    }

    /// <summary>
    /// A run of the same pack that loaded no save at all: there is no recorded code to report and no verdict
    /// to reach, and both fields say so by being null rather than by an empty list a reader would take for a
    /// save made with no code.
    /// </summary>
    [Test]
    public void Run_WithNoSaveToLoad_LeavesTheRecordedCodeAndTheVerdictOutOfItsAnswer()
    {
        using var packs = PackFolder.Create();

        var run = TheRunOver(packs.PackCarrying(ThePack, TheBuild("one")), "--json");

        using var summary = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.Code, Is.EqualTo(Ok), run.Error);
            Assert.That(
                summary.RootElement.GetProperty("savedCode").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                summary.RootElement.GetProperty("codeChanged").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// A save of a world whose packs brought no code at all, loaded back: the recorded code is a list of
    /// none rather than no list, and nothing says it moved. The bug this catches is a save with no code
    /// read as a save whose code went missing, which would report a rebuilt mod on every load of a world
    /// that never had one.
    /// </summary>
    [Test]
    public void Run_LoadingASaveOfPacksThatBroughtNoCode_ReportsNoRecordedCodeAndNoVerdict()
    {
        using var packs = PackFolder.Create();
        var pack = packs.Pack("plain", PackFolder.Manifest("plain"));
        var save = packs.PathOf(SaveFile);
        var scenario = TheScenarioOf(pack, TheModuleCompiledIn);
        Assert.That(TheRunOf(scenario, TheCatalogOfThatModule, "--save", save).Code, Is.EqualTo(Ok));

        var run = TheRunOf(scenario, TheCatalogOfThatModule, "--load", save, "--json");

        using var summary = JsonDocument.Parse(run.Output);
        var code = summary.RootElement.GetProperty("savedCode");
        Assert.Multiple(() =>
        {
            Assert.That(run.Code, Is.EqualTo(Ok), run.Error);
            Assert.That(code.GetProperty("total").GetInt32(), Is.EqualTo(0));
            Assert.That(code.GetProperty("shown").GetArrayLength(), Is.EqualTo(0));
            Assert.That(
                summary.RootElement.GetProperty("codeChanged").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// The module the mod compiled into these tests brings, which needs no pack of its own: a pack carrying
    /// no code still has to build a world for the save to be of something.
    /// </summary>
    private static string TheModuleCompiledIn => new DispatchModule().Id.ToString();

    private static ModuleCatalog TheCatalogOfThatModule => new(() => new DispatchModule());

    // The one file a page of recorded code holds, as the three strings that name a build of a mod.
    private static (string Pack, string Path, string Hash) TheOneFileOf(JsonElement code)
    {
        var shown = code.GetProperty("shown");
        Assert.That(shown.GetArrayLength(), Is.EqualTo(1), "the save was made over the one assembly");
        return (
            shown[0].GetProperty("pack").GetString()!,
            shown[0].GetProperty("path").GetString()!,
            shown[0].GetProperty("hash").GetString()!);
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
        var assembly = TheAssemblyOf(pack);
        return FormattableString.Invariant(
            $"pack '{assembly.PackId}' file '{assembly.Path}' 0x{assembly.Hash:X16}");
    }

    /// <summary>The hash of that pack's one assembly, written as every answer about code writes it.</summary>
    private static string TheHashOf(string pack) =>
        FormattableString.Invariant($"0x{TheAssemblyOf(pack).Hash:X16}");

    private static FingerprintedCode TheAssemblyOf(string pack)
    {
        using var packs = PackSet.Open([pack]);
        var loaded = LoadedCode.Of(packs);
        Assert.That(loaded.Fingerprinted, Has.Length.EqualTo(1), "the pack carries the one assembly");
        return loaded.Fingerprinted[0];
    }

    /// <summary>
    /// A world of the module the pack's code brings, which registers nothing: the save proves the load and
    /// the message proves which bytes it was made on, and neither says anything about what a mod may do.
    /// </summary>
    private static string TheScenarioOver(string pack) =>
        TheScenarioOf(pack, TheModulesId);

    private static string TheScenarioOf(string pack, string module) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:a-rebuilt-mods-save",
          "packs": ["{{pack.Replace('\\', '/')}}"],
          "modules": [{ "id": "{{module}}", "version": "1.0.0" }],
          "seed": 3,
          "ticks": {{Ticks}},
          "assertions": []
        }
        """;

    private (int Code, string Output, string Error) TheRunOver(string pack, params string[] more) =>
        TheRunOf(TheScenarioOver(pack), catalog: null, more);

    private (int Code, string Output, string Error) TheRunOf(
        string scenarioText, ModuleCatalog? catalog, params string[] more)
    {
        var scenario = _scenarios.Write(scenarioText);
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", scenario, "--runs", _runs.Path, "--threads", OneThread, .. more],
            written, problems, new FakeClock(Now), catalog ?? new ModuleCatalog());
        return (exitCode, written.ToString(), problems.ToString());
    }
}
