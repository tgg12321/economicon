// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod of the authority tier reaching a world through a pack's own code (work/m6-code-fingerprint/goal.md,
/// "Single-machine worlds"): the tier is read off the assembly the loader opened, so a two-peer start is
/// refused naming the mod's system and the run report of that world says it is single-machine and why. The
/// mod is never referenced for its types and never lies beside the tests, so the only copy of it a run can
/// reach is the one the pack carries - a tier read from a copy the test's own build put there would say
/// nothing about what the loader saw.
/// </summary>
public class LoadedAuthorityModTests
{
    private const int Ok = 0;

    private const int EngineError = 3;

    private const string ThePack = "authority";

    /// <summary>
    /// The module the pack's assembly declares, which the catalog the host hands in has not. A module is
    /// namespaced by the pack that brings it, so the pack carrying this mod is named for that namespace.
    /// </summary>
    private const string TheModulesId = "authority:climate";

    /// <summary>The system of that module, built to the tier whose results hold on one machine.</summary>
    private const string TheModsSystem = "authority:warming";

    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    /// <summary>
    /// Catches a start that reads a tier only off the assemblies the binary was built with: the mod's
    /// assembly is opened by the loader into a context of its own, and a session that could not see the
    /// stamp there would let two peers run a world whose results hold on one machine alone.
    /// </summary>
    [Test]
    public void Run_OfAPackWhoseCodeBringsAnAuthorityTierSystem_AsPeers_IsRefusedNamingTheModsSystem()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ClimateScenario(packs.PackCarrying(ThePack, TheAuthorityTierMod)));

        var exitCode = RunScenario(path, out var output, out var error, "--peers", "2", "--json");

        var refusal = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError), output);
            Assert.That(refusal.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(refusal.GetProperty("what").GetString(), Is.EqualTo("a system of the authority tier"));
            Assert.That(refusal.GetProperty("found").GetString(), Is.EqualTo(TheModsSystem));
            Assert.That(error, Does.Contain(TheModsSystem));
        });
    }

    /// <summary>
    /// The same world run on one machine, which is what it is for: the report says it is single-machine and
    /// names the mod's system as the reason, so an agent reading the file knows the run's state cannot be
    /// compared with another machine's without opening the world.
    /// </summary>
    [Test]
    public void Report_OfARunOfAPackWhoseCodeBringsAnAuthorityTierSystem_SaysItIsSingleMachine_NamingThatSystem()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ClimateScenario(packs.PackCarrying(ThePack, TheAuthorityTierMod)));

        var exitCode = RunScenario(path, out var output, out var error);

        var single = TheReportOfTheRunIn(output).GetProperty("singleMachine");
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(single.GetProperty("is").GetBoolean(), Is.True);
            Assert.That(TheSystemsOf(single), Is.EqualTo(new[] { TheModsSystem }));
            Assert.That(single.GetProperty("why").GetString(), Does.Contain(TheModsSystem));
        });
    }

    // The mod as any pack's bytes, read from the folder the build staged it in: nothing of the test's own
    // build puts a copy where the run's own loader could find one.
    private static byte[] TheAuthorityTierMod =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "authoritytier", "TestMod.Authority.dll"));

    private static string[] TheSystemsOf(JsonElement singleMachine) =>
    [
        .. singleMachine.GetProperty("systems").EnumerateArray().Select(system => system.GetString()!),
    ];

    // The climate module's own scenario: its system warms every reading by one a tick, so the claim only
    // holds where the module the pack brought registered and ran.
    private static string ClimateScenario(string pack) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:climate-from-a-pack",
          "packs": ["{{pack.Replace('\\', '/')}}"],
          "modules": [{ "id": "{{TheModulesId}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 4,
          "settings": { "checkpointInterval": 1 },
          "assertions": [
            { "select": "authority:readings/0/0", "expected": 4, "tick": 3 }
          ]
        }
        """;

    private static JsonElement TheReportOfTheRunIn(string output)
    {
        const string WrittenTo = " written to ";
        var said = output.Split(Environment.NewLine).First(line => line.Contains(WrittenTo, StringComparison.Ordinal));
        var folder = said[(said.IndexOf(WrittenTo, StringComparison.Ordinal) + WrittenTo.Length)..];
        return JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;
    }

    private int RunScenario(string path, out string output, out string error, params string[] more)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", "1", .. more],
            written,
            problems,
            new FakeClock(Now),
            new ModuleCatalog());
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
