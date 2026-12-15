// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ serve &lt;scenario&gt;</c>: a world that is built and then stays where it is until a
/// request moves it, reachable by whoever can read the connection file its run folder holds, and ended by a
/// stop request. Everything here goes through the one entry point a host calls, as a client would.
/// </summary>
public class ServeCommandTests
{
    // Design section 9: 0 the serve did what it was asked, 2 a usage error.
    private const int Ok = 0;

    // No scenario here splits its work, so the served world is given the one thread that calls it
    // (RunCommandTests says the same of a run).
    private const string OneThread = "1";

    // Long enough that a busy machine is not called a failure, short enough to stay a fast test: nothing
    // here waits for it unless the serve is broken.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    // Long enough for a tick to have run had the world not been paused: a tick of this scenario is
    // microseconds, so a world still at tick 0 after this is a world nothing is advancing.
    private static readonly TimeSpan LongEnoughForATick = TimeSpan.FromMilliseconds(150);

    private const string DiagLoad = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Serve_WritesAConnectionFileNamingTheAddressItListensOnAndThisRunsToken()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));

        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(serving.Folder, ConnectionFile.Name)));

        Assert.Multiple(() =>
        {
            Assert.That(file.RootElement.GetProperty("formatVersion").GetInt32(), Is.EqualTo(ConnectionFile.Format));
            Assert.That(file.RootElement.GetProperty("runId").GetString(), Is.EqualTo(Path.GetFileName(serving.Folder)));
            Assert.That(file.RootElement.GetProperty("endpoint").GetString(), Does.Match("^(pipe://|tcp://127.0.0.1:).+"));
            Assert.That(file.RootElement.GetProperty("token").GetString(), Does.Match("^[A-Za-z0-9_-]{43}$"));
        });
    }

    // The token is what stands between this world and anything else on the machine that can reach the
    // address, so the file that carries it is readable by its own user alone.
    [Test]
    public void Serve_WritesAConnectionFileNobodyButTheCurrentUserCanRead()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));

        var path = Path.Combine(serving.Folder, ConnectionFile.Name);

        Assert.That(WhoCanReadTheFileAt(path), Is.EqualTo(WhoeverThisOperatingSystemNamesForTheCurrentUser()));
    }

    // A token stops being a secret the moment a second run shares it: a client of yesterday's world would
    // be let into today's.
    [Test]
    public void Serve_TwiceOfTheSameScenario_GivesTheTwoRunsDifferentTokens()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DiagLoad);

        string first;
        using (var serving = StartServing(path))
        {
            first = TokenOf(serving.Folder);
        }

        using var second = StartServing(path);

        Assert.That(TokenOf(second.Folder), Is.Not.EqualTo(first));
    }

    // The owner's paused start (goal.md, Decisions already made): a served world is built and then waits.
    [Test]
    public void Serve_WithNoRequestSent_LeavesTheWorldAtTickZero()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        // Asked over and again for as long as a handful of ticks would take: a serve that ran ticks of its
        // own would have left tick 0 inside that, and there is nothing else to wait on in a world that is
        // meant to stand still.
        var moved = SpinWait.SpinUntil(
            () => !string.Equals(
                client.Call("world:tick"), Answered(1, """{"tick":0}"""), StringComparison.Ordinal),
            LongEnoughForATick);

        Assert.That(moved, Is.False, "the world ticked with nothing asking it to");
    }

    [Test]
    public void Step_AdvancesTheWorldOneTick_AndAnswersTheTickItIsNowAt()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        var stepped = client.Call("world:step");

        Assert.Multiple(() =>
        {
            Assert.That(stepped, Is.EqualTo(Answered(1, """{"tick":1}""")));
            Assert.That(client.Call("world:tick", id: 2), Is.EqualTo(Answered(2, """{"tick":1}""")));
        });
    }

    [Test]
    public void Stop_EndsTheServe_ClosesTheAddress_AndLeavesTheRunFolderAsARunThatEnded()
    {
        using var scenarios = ScenarioFolder.Create();
        var serving = StartServing(scenarios.Write(DiagLoad));
        var folder = serving.Folder;
        var address = ControlCaller.AddressOf(folder);

        string stopped;
        using (var client = ControlCaller.ConnectTo(folder))
        {
            _ = client.Call("world:step");
            stopped = client.Call("host:stop", id: 2);
        }

        var exitCode = serving.WaitForItToEnd();
        Assert.Multiple(() =>
        {
            Assert.That(stopped, Is.EqualTo(Answered(2, """{"tick":1}""")));
            Assert.That((exitCode, serving.Problems), Is.EqualTo((Ok, string.Empty)));
            Assert.That(File.Exists(Path.Combine(folder, RunFiles.Report)), Is.True, "the run folder holds its report");
            Assert.That(
                File.Exists(Path.Combine(folder, ConnectionFile.Name)),
                Is.False,
                "the connection file of a serve that ended is gone");
            Assert.That(
                () => ControlCaller.ConnectTo(address, "whatever", millisecondsToWait: 250),
                Throws.Exception,
                "nothing answers at the address any more");
        });
    }

    private static string Answered(int id, string result) =>
        FormattableString.Invariant($$"""{"jsonrpc":"2.0","id":{{id}},"result":{{result}}}""");

    private static string TokenOf(string runFolder)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(runFolder, ConnectionFile.Name)));
        return file.RootElement.GetProperty("token").GetString()!;
    }

    // Windows keeps a list of rules on the file; Linux and macOS keep a mode, which is read back as the
    // names of the three who could read it (ControlListenerTests asks the same of the listener's address).
    private static string[] WhoCanReadTheFileAt(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return WhoTheRulesOnTheWindowsFileAllow(path);
        }

        var mode = File.GetUnixFileMode(path);
        return
        [
            .. new[] { UnixFileMode.UserRead, UnixFileMode.GroupRead, UnixFileMode.OtherRead }
                .Where(read => mode.HasFlag(read))
                .Select(read => read.ToString()),
        ];
    }

    [SupportedOSPlatform("windows")]
    private static string[] WhoTheRulesOnTheWindowsFileAllow(string path)
    {
        var rules = new FileInfo(path).GetAccessControl()
            .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(NTAccount));
        return [.. rules.Cast<AuthorizationRule>().Select(rule => rule.IdentityReference.Value)];
    }

    private static string[] WhoeverThisOperatingSystemNamesForTheCurrentUser() =>
        OperatingSystem.IsWindows()
            ? [WindowsIdentity.GetCurrent().Name]
            : [nameof(UnixFileMode.UserRead)];

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(Now));

    /// <summary>
    /// One <c>econ serve</c> running on a thread of its own, as it runs in a shell: a test drives it as a
    /// client and reads its exit code once a stop request has ended it.
    /// </summary>
    private sealed class Serving : IDisposable
    {
        private readonly Thread _thread;
        private readonly StringWriter _written = new();
        private readonly StringWriter _problems = new();
        private int _exitCode = -1;

        private Serving(string[] options, TimeProvider time) =>
            _thread = new Thread(() =>
                _exitCode = Program.Run(options, _written, _problems, time, ModuleCatalog.OfTheEngine))
            {
                IsBackground = true,
                Name = "econ serve under test",
            };

        /// <summary>The run folder this serve wrote its connection file into.</summary>
        public string Folder { get; private set; } = string.Empty;

        public string Problems => _problems.ToString();

        public static Serving Start(string[] options, RunsFolder runs, TimeProvider time)
        {
            var serving = new Serving(options, time);
            serving._thread.Start();
            serving.Folder = serving.WaitForTheConnectionFile(runs);
            return serving;
        }

        /// <summary>The exit code the serve left, once the stop request it was sent has ended it.</summary>
        public int WaitForItToEnd()
        {
            if (!_thread.Join(Patience))
            {
                throw new TimeoutException($"econ serve did not end. It said: {_problems}");
            }

            return _exitCode;
        }

        public void Dispose()
        {
            if (_thread.IsAlive)
            {
                StopIt();
            }

            _written.Dispose();
            _problems.Dispose();
        }

        // So a test that failed before it stopped the serve does not leave a world holding its run folder.
        private void StopIt()
        {
            using (var client = ControlCaller.ConnectTo(Folder))
            {
                _ = client.Call("host:stop", id: int.MaxValue);
            }

            _ = _thread.Join(Patience);
        }

        private string WaitForTheConnectionFile(RunsFolder runs)
        {
            string? folder = null;
            if (!SpinWait.SpinUntil(() => (folder = TheServedFolderIn(runs)) is not null, Patience))
            {
                throw new TimeoutException($"econ serve wrote no connection file. It said: {_problems}");
            }

            return folder!;
        }

        private static string? TheServedFolderIn(RunsFolder runs) =>
            runs.Runs().FirstOrDefault(run => File.Exists(Path.Combine(run, ConnectionFile.Name)));
    }
}
