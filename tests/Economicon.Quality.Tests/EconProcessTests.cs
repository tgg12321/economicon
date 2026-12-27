// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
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

    private const string ConnectionFileName = "control.json";

    // econ.dll is beside these tests because the project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    // The engine's own scenario, out of the checkout these tests were built in: a world that is built in a
    // moment, claims nothing, and so passes once a client has stopped it.
    private static readonly string DiagLoadScenario = Path.Combine(Worktree.Root, "scenarios", "diag-load.json");

    // Short enough that starting a world and serving it is not waited out in steps of it.
    private static readonly TimeSpan BetweenLooksForTheServedWorld = TimeSpan.FromMilliseconds(20);

    [Test]
    public async Task InfoJson_ExitsZero_WithTheOneJsonLineOnStandardOutput_AndNothingOnStandardError()
    {
        // The job threads are the one fact about the machine in the line, and the processors a process may
        // use are fixed as it starts: the agent job confines agent work to a set of them, and the set a job
        // made now would hold is not the set the job holding this process was made with (scripts/agent-job.ps1),
        // so this process and an econ it starts need not read the same count. So the econ started here is
        // given the count this process read, and reports the default for the processors it may use -- that
        // count (work/m1-jobs/goal.md, *Done when*, "Visible").
        var logicalProcessors = Environment.ProcessorCount;

        var econ = await RunEconSeeingAsync(logicalProcessors, "info", "--json");

        var engine = $$"""
            {"engine":"{{EngineInfo.Name}}","contractVersion":{{EngineInfo.ContractVersion}},"simulationVersion":{{EngineInfo.SimulationVersion}},
            """;
        var assemblies = """
            "assemblies":[{"name":"Economicon.Core","tier":"L","publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]},{"name":"Economicon.Sim","tier":"L","publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]},{"name":"Economicon.Platform","tier":null,"presentation":true,"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]},{"name":"Economicon.UI","tier":null,"presentation":true,"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]},{"name":"Economicon.DevTools","tier":null,"presentation":true,"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]},{"name":"Economicon.Host","tier":null,"presentation":true,"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]},{"name":"Economicon.Audio","tier":null,"presentation":true,"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]},{"name":"econ","tier":null}],
            """;
        // The two facts about the machine are read off the line the process printed and not off this one: a
        // process started here is not always given the processors this one has (inside the agent job the test
        // host is held to a set of them and the econ it starts was not), so what is held here is the rule
        // between them - the logical processors less one - on the count the run itself was given
        // (work/m1-jobs/goal.md, *Done when*, "Visible"; progress.md, T18).
        var processors = ProcessorsThisRunCounted(econ.StandardOutput);
        var machine = $$"""
            "logicalProcessors":{{processors}},"jobThreads":{{Cli.JobThreads.DefaultFor(processors)}}}
            """;
        // A line feed and not this machine's newline: the one JSON line of a real process, as CI compares it
        // between the JIT and the native build.
        Assert.Multiple(() =>
        {
            Assert.That(processors, Is.Positive);
            Assert.That(econ, Is.EqualTo(new CommandResult(Ok, engine + assemblies + machine + "\n", "")));
        });
    }

    // The processors a run may use decide its job threads, and a run is told how many it has: the runtime
    // reads DOTNET_PROCESSOR_COUNT as the count it may use, however many the machine holds
    // (https://learn.microsoft.com/en-us/dotnet/core/runtime-config/threading). So the rule above is held to
    // a number neither this machine nor its load can move, which is what fails if the line is ever read as
    // the count of the process that started it.
    [Test]
    public async Task InfoJson_OfARunGivenFourProcessors_SaysFourOfThemAndThreeJobThreads()
    {
        var econ = await RunEconGivenProcessorsAsync(FourProcessors, "info", "--json");

        Assert.That(
            econ.StandardOutput,
            Does.Contain("""
                "logicalProcessors":4,"jobThreads":3}
                """));
    }

    // The count a run of this test's own is given, small enough that no machine in the gate has fewer.
    private const int FourProcessors = 4;

    // What the one JSON line says the run counted, which is the one number in it this machine cannot be
    // asked for.
    private static int ProcessorsThisRunCounted(string standardOutput)
    {
        using var line = JsonDocument.Parse(standardOutput);
        return line.RootElement.GetProperty("logicalProcessors").GetInt32();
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

    // Only here do a serve and a client meet as two processes, which is where the connection file is held
    // open by one while the other withdraws it: a client holds the file open for as long as its read takes,
    // and the serve unlinks it as it ends. Windows will not unlink a file a reader holds any other way than
    // sharing its deletion, which is how a client holds it (ConnectionFile), so the file is gone here while
    // the client still has it open -- the withdrawal waits for nothing and no load can make it late.
    [Test]
    public async Task Stop_WhileAClientHoldsTheConnectionFileOpen_FinishesTheRun_AndTakesTheFileWithIt()
    {
        using var folder = ScratchFolder.Create();
        var runs = folder.PathOf("runs");
        using var serve = RunningCommand.Start(
            folder.Root, "dotnet", [Econ, "serve", DiagLoadScenario, "--runs", runs]);
        var run = await TheServedRunFolderIn(runs);
        var connectionFile = Path.Combine(run, ConnectionFileName);

        using var held = File.Open(
            connectionFile, FileMode.Open, FileAccess.Read, Session.ConnectionFile.SharedSoTheServeCanWithdrawIt);
        var stop = await RunEconAsync("call", "host:stop", "--run", run);

        var served = await serve.WaitAsync(RunTimeout);
        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(run, "report.json")));
        Assert.Multiple(() =>
        {
            Assert.That((stop.ExitCode, stop.StandardError), Is.EqualTo((Ok, "")));
            Assert.That((served.ExitCode, served.StandardError), Is.EqualTo((Ok, "")));
            Assert.That(report.RootElement.GetProperty("pass").GetBoolean(), Is.True, "the run passed");
            Assert.That(connectionFile, Does.Not.Exist);
            Assert.That(held.ReadByte(), Is.EqualTo('{'), "the client reads on through the withdrawal");
        });
    }

    // The other side of that: a program holding the file without sharing its deletion -- an editor, a
    // scanner, the owner reading it -- can keep Windows from unlinking it for as long as it likes. The run is
    // over either way, and its report and its exit code are not worth a file left in a folder no later run
    // reuses.
    [Test]
    public async Task Stop_WhileAReaderNeverLetsGoOfTheConnectionFile_StillFinishesTheRun()
    {
        using var folder = ScratchFolder.Create();
        var runs = folder.PathOf("runs");
        using var serve = RunningCommand.Start(
            folder.Root, "dotnet", [Econ, "serve", DiagLoadScenario, "--runs", runs]);
        var run = await TheServedRunFolderIn(runs);

        using var held = File.Open(
            Path.Combine(run, ConnectionFileName), FileMode.Open, FileAccess.Read, FileShare.Read);
        var stop = await RunEconAsync("call", "host:stop", "--run", run);

        var served = await serve.WaitAsync(RunTimeout);
        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(run, "report.json")));
        Assert.Multiple(() =>
        {
            Assert.That((stop.ExitCode, stop.StandardError), Is.EqualTo((Ok, "")));
            Assert.That((served.ExitCode, served.StandardError), Is.EqualTo((Ok, "")));
            Assert.That(report.RootElement.GetProperty("pass").GetBoolean(), Is.True, "the run passed");
        });
    }

    private static Task<CommandResult> RunEconAsync(params string[] arguments) =>
        RunEconInAsync(AppContext.BaseDirectory, arguments);

    // econ is started knowing how many logical processors it may use: the runtime answers
    // Environment.ProcessorCount with this count and leaves affinity and any CPU quota out of it
    // (dotnet/runtime src/coreclr/inc/clrconfigvalues.h, EXTERNAL_ProcessorCount W("PROCESSOR_COUNT"),
    // "the number of processors available for the process, which is returned by Environment.ProcessorCount";
    // src/coreclr/vm/util.cpp takes a value of 1 to 65535 ahead of both). Measured here: inside the agent job,
    // which allows 24, an econ given 32 reports 31 job threads (progress.md, T13).
    private static async Task<CommandResult> RunEconSeeingAsync(int logicalProcessors, params string[] arguments)
    {
        var processors = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DOTNET_PROCESSOR_COUNT"] = $"{logicalProcessors}",
        };
        using var econ = RunningCommand.Start(AppContext.BaseDirectory, "dotnet", [Econ, .. arguments], processors);
        return await econ.WaitAsync(RunTimeout);
    }

    // Started through dotnet, as CI's NativeAOT job starts the JIT build: econ's own launcher looks for a
    // global .NET install, not for the dotnet on the path.
    private static Task<CommandResult> RunEconInAsync(string workingDirectory, params string[] arguments) =>
        Command.RunAsync(workingDirectory, RunTimeout, "dotnet", [Econ, .. arguments]);

    // As above, with the processors the run may use fixed rather than taken from this machine.
    private static Task<CommandResult> RunEconGivenProcessorsAsync(int processors, params string[] arguments) =>
        Command.RunWithAsync(
            AppContext.BaseDirectory,
            RunTimeout,
            ("DOTNET_PROCESSOR_COUNT", processors.ToString(CultureInfo.InvariantCulture)),
            "dotnet",
            [Econ, .. arguments]);

    // A serve writes the connection file once its world stands, so the file is the world being served.
    private static async Task<string> TheServedRunFolderIn(string runs)
    {
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < RunTimeout)
        {
            if (TheServedRunIn(runs) is { } served)
            {
                return served;
            }

            await Task.Delay(BetweenLooksForTheServedWorld);
        }

        throw new TimeoutException($"No world was being served out of '{runs}' within {RunTimeout}.");
    }

    private static string? TheServedRunIn(string runs) =>
        Directory.Exists(runs)
            ? Directory.GetDirectories(runs)
                .FirstOrDefault(run => File.Exists(Path.Combine(run, ConnectionFileName)))
            : null;
}
