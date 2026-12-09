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
    private static readonly TimeSpan RunTimeout = TimeSpan.FromSeconds(30);

    [Test]
    public async Task InfoJson_ExitsZero_WithTheOneJsonLineOnStandardOutput_AndNothingOnStandardError()
    {
        var econ = await RunEconAsync("info", "--json");

        var engine = $$"""
            {"engine":"{{EngineInfo.Name}}","contractVersion":{{EngineInfo.ContractVersion}},
            """;
        // The job threads are the one fact about the machine in the line: the process started here may use
        // the processors this one may, so it reads the count this test reads (work/m1-jobs/goal.md, *Done
        // when*, "Visible").
        var assemblies = $$"""
            "assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}],"jobThreads":{{Cli.JobThreads.Default}}}
            """;
        Assert.That(econ, Is.EqualTo(new CommandResult(Ok, engine + assemblies + Environment.NewLine, "")));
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

        var usage = "Unknown command 'frobnicate'. Commands: bench, diag, info" + Environment.NewLine;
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
