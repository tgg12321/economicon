// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The built econ, started as a process. What each command writes is tested in-process (InfoCommandTests);
/// only here does Main run, so only here is it seen which console stream gets what and what the process exits with.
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
        const string Assemblies = """
            "assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}
            """;
        Assert.That(econ, Is.EqualTo(new CommandResult(Ok, engine + Assemblies + Environment.NewLine, "")));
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

        var usage = "Unknown command 'frobnicate'. Commands: diag, info" + Environment.NewLine;
        Assert.That(econ, Is.EqualTo(new CommandResult(UsageError, "", usage)));
    }

    // econ.dll is beside these tests because the project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration. Started through dotnet, as CI's NativeAOT job starts the
    // JIT build: econ's own launcher looks for a global .NET install, not for the dotnet on the path.
    private static Task<CommandResult> RunEconAsync(params string[] arguments) =>
        Command.RunAsync(
            AppContext.BaseDirectory,
            RunTimeout,
            "dotnet", [Path.Combine(AppContext.BaseDirectory, "econ.dll"), .. arguments]);
}
