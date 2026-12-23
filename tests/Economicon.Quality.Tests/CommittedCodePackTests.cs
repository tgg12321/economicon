// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Mods;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The one pack committed in this repo that carries code, read where it lies. Its assembly's bytes are
/// committed rather than built here, because a build carries the machine it was built on
/// (work/m6-code-fingerprint/progress.md, T7): a pack whose code this repo rebuilt could not give one
/// fingerprint on Windows, Linux and macOS, which is the one thing CI compares it for. So the hash is pinned
/// here, and the verbs a host reads a pack through are asked for it over the committed folder itself.
/// </summary>
public class CommittedCodePackTests
{
    private const int Ok = 0;

    /// <summary>The pack folder as it lies in the repo, which is what a host would be handed.</summary>
    private static readonly string ThePackFolder =
        Path.Combine(Worktree.Root, "testmods", "packs", "testpack-rebuilt-code");

    private const string ThePackId = "testrebuilt";

    /// <summary>The module its assembly declares, which no catalog of the engine's own has.</summary>
    private const string TheModulesId = "testrebuilt:count";

    private const string TheAssemblyPath = "code/TestMod.Rebuilt.dll";

    /// <summary>
    /// The hash of the bytes committed, and the reason they are committed: this number is the same on every
    /// machine because the file is. A fixture rebuilt and committed again is a different file and fails here
    /// first, before three machines are compared over it.
    /// </summary>
    private const ulong TheHashOfTheBytesCommitted = 0xB5AE85EE3F186417;

    private static readonly string TheHashAsPrinted =
        FormattableString.Invariant($"0x{TheHashOfTheBytesCommitted:X16}");

    /// <summary>A run takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // econ.dll is beside these tests because the project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    // The bug this catches: a hash taken over anything but the file's own bytes - a path, a file time, a
    // name - which would read the same here and differ the moment another machine took it.
    [Test]
    public void Code_OfTheCommittedCodePack_IsTheHashOfTheBytesCommitted()
    {
        using var packs = PackSet.Open([ThePackFolder]);

        var code = LoadedCode.Of(packs);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
            Assert.That(code.Ok, Is.True, string.Join("; ", code.Errors.Select(fault => fault.ToString())));
            Assert.That(
                code.Fingerprinted.Select(assembly => (assembly.PackId, assembly.Path, assembly.Hash)),
                Is.EqualTo(new[] { (ThePackId, TheAssemblyPath, TheHashOfTheBytesCommitted) }));
        });
    }

    // What a host sees of a pack before a line of its code runs, over the committed folder itself: the same
    // number, through the verb an agent reads it with.
    [Test]
    [Category("Slow")]
    public async Task ContentCode_OverTheCommittedCodePack_PrintsThatHash()
    {
        var econ = await RunEconAsync("content", "code", ThePackFolder, "--json");

        using var printed = JsonDocument.Parse(econ.StandardOutput);
        var pack = printed.RootElement.GetProperty("code").GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That((econ.ExitCode, econ.StandardError), Is.EqualTo((Ok, "")));
            Assert.That(pack.GetProperty("id").GetString(), Is.EqualTo(ThePackId));
            Assert.That(TheHashedFilesOf(pack), Is.EqualTo(new[] { (TheAssemblyPath, TheHashAsPrinted) }));
        });
    }

    // The same pack through the other way in: a run whose world is built out of the module that pack's code
    // brings, reporting the code it was made with. The module is in no catalog the engine ships, so a run
    // that did not load the pack's assembly could not have played at all.
    [Test]
    [Category("Slow")]
    public async Task Run_OfAScenarioNamingTheCommittedCodePack_PlaysItsModule_AndReportsThatHash()
    {
        using var folder = ScratchFolder.Create();
        var scenario = folder.Write("committed-code-pack.json", TheScenarioOverThePack);

        var econ = await RunEconAsync("run", scenario, "--runs", folder.PathOf("runs"), "--threads", "1");

        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(TheReportOfTheRunIn(econ.StandardOutput)));
        var pack = report.RootElement.GetProperty("run").GetProperty("code")[0];
        Assert.Multiple(() =>
        {
            Assert.That((econ.ExitCode, econ.StandardError), Is.EqualTo((Ok, "")));
            Assert.That(econ.StandardOutput, Does.Contain($"1 pack: {ThePackId} 1.0.0"));
            Assert.That(
                report.RootElement.GetProperty("scenario").GetProperty("modules")[0].GetProperty("id").GetString(),
                Is.EqualTo(TheModulesId));
            Assert.That(pack.GetProperty("pack").GetString(), Is.EqualTo(ThePackId));
            Assert.That(TheAssembliesOf(pack), Is.EqualTo(new[] { (TheAssemblyPath, TheHashAsPrinted) }));
        });
    }

    /// <summary>
    /// A world of the module the committed pack brings: it registers nothing, so the run proves the load and
    /// nothing about what a mod may do, which the mod loader's own tests are of.
    /// </summary>
    private static string TheScenarioOverThePack =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:the-committed-code-pack",
          "packs": ["{{ThePackFolder.Replace('\\', '/')}}"],
          "modules": [{ "id": "{{TheModulesId}}", "version": "1.0.0" }],
          "seed": 1,
          "ticks": 2,
          "settings": { "checkpointInterval": 1 },
          "assertions": []
        }
        """;

    private static (string Path, string Hash)[] TheHashedFilesOf(JsonElement pack) =>
    [
        .. pack.GetProperty("hashed").GetProperty("shown").EnumerateArray()
            .Select(file => (file.GetProperty("path").GetString()!, file.GetProperty("hash").GetString()!)),
    ];

    private static (string Path, string Hash)[] TheAssembliesOf(JsonElement pack) =>
    [
        .. pack.GetProperty("assemblies").EnumerateArray()
            .Select(file => (file.GetProperty("path").GetString()!, file.GetProperty("hash").GetString()!)),
    ];

    private static string TheReportOfTheRunIn(string output)
    {
        const string WrittenTo = " written to ";
        var said = output.Split('\n').First(line => line.Contains(WrittenTo, StringComparison.Ordinal));
        var folder = said[(said.IndexOf(WrittenTo, StringComparison.Ordinal) + WrittenTo.Length)..].Trim();
        return Path.Combine(folder, "report.json");
    }

    // Started through dotnet, as the other process tests of this project start it.
    private static Task<CommandResult> RunEconAsync(params string[] arguments) =>
        Command.RunAsync(AppContext.BaseDirectory, RunTimeout, "dotnet", [Econ, .. arguments]);
}
