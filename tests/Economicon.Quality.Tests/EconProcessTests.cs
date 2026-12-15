// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The built econ, started as a process. What each command writes is tested in-process (InfoCommandTests,
/// DiagCommandTests); only here does Main run, so only here is it seen which console stream gets what and
/// what the process exits with.
/// </summary>
[Category("Slow")]
public class EconProcessTests
{
    // Design section 9: 0 ok, 2 usage error.
    private const int Ok = 0;
    private const int UsageError = 2;

    /// <summary>A run takes about 0.1 s; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    [Test]
    public async Task InfoJson_ExitsZero_WithTheOneJsonLineOnStandardOutput_AndNothingOnStandardError()
    {
        var econ = await RunEconAsync("info", "--json");

        var engine = $$"""
            {"engine":"{{EngineInfo.Name}}","contractVersion":{{EngineInfo.ContractVersion}},"simulationVersion":{{EngineInfo.SimulationVersion}},
            """;
        // The job threads are the one fact about the machine in the line: the process started here may use
        // the processors this one may, so it reads the count this test reads (work/m1-jobs/goal.md, *Done
        // when*, "Visible").
        var assemblies = $$"""
            "assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"Economicon.Sim","tier":"L"},{"name":"Economicon.Platform","tier":null,"presentation":true},{"name":"Economicon.UI","tier":null,"presentation":true},{"name":"econ","tier":null}],"jobThreads":{{Cli.JobThreads.Default}}}
            """;
        // A line feed and not this machine's newline: the one JSON line of a real process, as CI compares it
        // between the JIT and the native build.
        Assert.That(econ, Is.EqualTo(new CommandResult(Ok, engine + assemblies + "\n", "")));
    }

    // Two processes, each writing its own file: the comparison CI makes between four machines means nothing
    // until one machine's own two runs agree, and only here does the trail cross a process boundary.
    [Test]
    public async Task HashTrail_WrittenByTwoProcesses_IsTheSameBytes()
    {
        using var folder = ScratchFolder.Create();
        var first = folder.PathOf("first.txt");
        var second = folder.PathOf("second.txt");

        var one = await RunEconAsync("hash-trail", "engine", "--out", first);
        var two = await RunEconAsync("hash-trail", "engine", "--out", second);

        Assert.Multiple(() =>
        {
            Assert.That((one.ExitCode, one.StandardError), Is.EqualTo((Ok, "")));
            Assert.That((two.ExitCode, two.StandardError), Is.EqualTo((Ok, "")));
            Assert.That(File.ReadAllBytes(second), Is.EqualTo(File.ReadAllBytes(first)).And.Not.Empty);
        });
    }

    [Test]
    public async Task Info_ExitsZero_WithItsTextOnStandardOutput_AndNothingOnStandardError()
    {
        var econ = await RunEconAsync("info");

        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardOutput, Does.StartWith($"{EngineInfo.Name} (contract v{EngineInfo.ContractVersion})"));
            Assert.That(econ.StandardError, Is.Empty);
        });
    }

    [Test]
    public async Task UnknownVerb_ExitsTwo_WithTheUsageMessageOnStandardError_AndNothingOnStandardOutput()
    {
        var econ = await RunEconAsync("frobnicate");

        // The names come from the one verb table, not from a second list written down here: a verb added to
        // the table is in this expectation the moment it is in the message (progress.md, T10).
        var usage = $"Unknown command 'frobnicate'. Commands: {Cli.Verbs.Names}{Environment.NewLine}";
        Assert.That(econ, Is.EqualTo(new CommandResult(UsageError, "", usage)));
    }

    // Started in a folder of its own and told nothing about where runs go: only here is it seen that they go
    // to runs/ in the current directory and that the paths printed are absolute.
    [Test]
    public async Task DiagJson_ExitsZero_WithTheOneJsonObjectOnStandardOutput_AndTheThreeFilesAtThePathsItPrints()
    {
        using var folder = ScratchFolder.Create();

        var econ = await RunEconInAsync(folder.Root, "diag", "--json");

        Assert.That((econ.ExitCode, econ.StandardError), Is.EqualTo((Ok, "")));
        var lines = econ.StandardOutput.Split(Environment.NewLine);
        using var summary = JsonDocument.Parse(lines[0]);
        var fields = summary.RootElement.EnumerateObject().Select(field => (field.Name, field.Value.GetString())).ToArray();
        var run = Directory.GetDirectories(folder.PathOf("runs")).Single();
        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(lines[1], Is.Empty);
            Assert.That(fields, Is.EqualTo(new[]
            {
                ("runId", Path.GetFileName(run)),
                ("log", Path.Combine(run, "log.jsonl")),
                ("metrics", Path.Combine(run, "metrics.json")),
                ("trace", Path.Combine(run, "trace.json")),
            }));
            Assert.That(fields[1..].Select(file => file.Item2), Is.All.Exist);
        });
    }

    private static Task<CommandResult> RunEconAsync(params string[] arguments) =>
        RunEconInAsync(AppContext.BaseDirectory, arguments);

    // econ.dll is beside these tests because the project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration. Started through dotnet, as CI's NativeAOT job starts the
    // JIT build: econ's own launcher looks for a global .NET install, not for the dotnet on the path.
    private static Task<CommandResult> RunEconInAsync(string workingDirectory, params string[] arguments) =>
        Command.RunAsync(
            workingDirectory,
            RunTimeout,
            "dotnet", [Path.Combine(AppContext.BaseDirectory, "econ.dll"), .. arguments]);
}
