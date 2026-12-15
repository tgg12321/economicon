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

    // Requests enough that the host went round its loop a dozen times, each a round trip through two
    // threads and far longer than a tick of this scenario (microseconds): a world answering 0 to every one
    // of them is a world nothing is advancing. Counted rather than timed, so the test asks the same of a
    // busy machine as of an idle one.
    private const int RequestsEnoughForATickToHaveRun = 12;

    // The only tick a world nothing has stepped was ever seen at.
    private static readonly int[] TickZeroAlone = [0];

    // Steps enough that an answer meant for one client, or a tick run twice, cannot pass as the right one,
    // and few enough that the whole exchange stays well inside a fast test.
    private const int StepsEach = 3;

    // Request ids a client picks itself; these two bands say at a glance which client an answer belongs to.
    private const int FirstClient = 10;
    private const int SecondClient = 20;

    private const string DiagLoad = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    // A world whose state hash is another one after every tick: its store holds a fold seeded with the tick,
    // so two runs of the same number of steps agree on the hash only if both ran every step. The diag load's
    // state stands still from tick to tick, which would leave a hash claim saying nothing.
    private const string ChunkedSum = """
        {
          "formatVersion": 2,
          "name": "test:chunked-sum",
          "modules": [{ "id": "summod:mod", "version": "1.0.0" }],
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

        var answered = TheTicksAnsweredOver(client, RequestsEnoughForATickToHaveRun);

        Assert.That(answered, Is.EqualTo(TickZeroAlone), "the world ticked with nothing asking it to");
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
    public void StateHash_AnswersTheTickTheWorldIsAt_AndTheHashOfTheStateThere()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        _ = client.Call("world:step");
        using var hashed = JsonDocument.Parse(client.Call("world:state-hash", id: 2));

        Assert.Multiple(() =>
        {
            Assert.That(hashed.RootElement.GetProperty("result").GetProperty("tick").GetInt32(), Is.EqualTo(1));
            Assert.That(
                hashed.RootElement.GetProperty("result").GetProperty("stateHash").GetString(),
                Does.Match("^[0-9a-f]{16}$"));
        });
    }

    // Both clients hold requests the host has not answered yet. It runs one at a time, so between them they
    // are answered with every tick the world passed through, each exactly once, and each client is answered
    // only about the requests it sent, in the order it sent them.
    [Test]
    public void TwoClientsAtOnce_WithRequestsInFlightFromBoth_AreEachAnsweredTheirOwn_OneRequestAtATime()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var first = ControlCaller.ConnectTo(serving.Folder);
        using var second = ControlCaller.ConnectTo(serving.Folder);

        SendStepsInTurns(first, second, StepsEach);
        var byFirst = AnswersTo(first, StepsEach);
        var bySecond = AnswersTo(second, StepsEach);

        Assert.Multiple(() =>
        {
            Assert.That(byFirst.Ids, Is.EqualTo(IdsOf(FirstClient)), "the first client's own ids, in order");
            Assert.That(bySecond.Ids, Is.EqualTo(IdsOf(SecondClient)), "the second client's own ids, in order");
            Assert.That(
                byFirst.Ticks.Concat(bySecond.Ticks).Order(),
                Is.EqualTo(Enumerable.Range(1, 2 * StepsEach)),
                "every tick of the world, each answered to one request only");
            Assert.That(byFirst.Ticks, Is.Ordered.Ascending, "the first client's requests ran in the order it sent them");
            Assert.That(bySecond.Ticks, Is.Ordered.Ascending, "the second client's requests ran in the order it sent them");
        });
    }

    // Two clients taking turns, each waiting for its answer: the order the requests arrived in is the order
    // the test sent them, so the ticks they are answered with are exactly that order.
    [Test]
    public void TwoClientsAtOnce_TakingTurns_AreAnsweredTheTicksInTheOrderTheirRequestsArrived()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var first = ControlCaller.ConnectTo(serving.Folder);
        using var second = ControlCaller.ConnectTo(serving.Folder);

        string[] answers =
        [
            first.Call("world:step", FirstClient + 1),
            second.Call("world:step", SecondClient + 1),
            first.Call("world:step", FirstClient + 2),
            second.Call("world:step", SecondClient + 2),
        ];

        Assert.That(
            answers,
            Is.EqualTo(new[]
            {
                Answered(FirstClient + 1, """{"tick":1}"""),
                Answered(SecondClient + 1, """{"tick":2}"""),
                Answered(FirstClient + 2, """{"tick":3}"""),
                Answered(SecondClient + 2, """{"tick":4}"""),
            }));
    }

    // The point of serving one request at a time: however many clients drive a world, it ends up in the
    // state those same requests leave it in when one client sends them, with nothing lost or run twice.
    [Test]
    public void StateHash_AfterInterleavedRequestsFromTwoClients_EqualsTheHashOfTheSameRequestsFromOneClient()
    {
        using var scenarios = ScenarioFolder.Create();
        var scenario = scenarios.Write(ChunkedSum);
        var catalog = new ModuleCatalog(() => new ChunkedSumModule());

        string byTwoClients;
        using (var serving = StartServing(scenario, catalog))
        using (var first = ControlCaller.ConnectTo(serving.Folder))
        using (var second = ControlCaller.ConnectTo(serving.Folder))
        {
            SendStepsInTurns(first, second, StepsEach);
            _ = AnswersTo(first, StepsEach);
            _ = AnswersTo(second, StepsEach);
            byTwoClients = StateHashOf(first);
        }

        using var again = StartServing(scenario, catalog);
        using var only = ControlCaller.ConnectTo(again.Folder);
        var beforeAnyStep = StateHashOf(only);
        SendStepsInTurns(only, only, StepsEach);
        _ = AnswersTo(only, 2 * StepsEach);

        Assert.Multiple(() =>
        {
            Assert.That(StateHashOf(only), Is.EqualTo(byTwoClients));
            Assert.That(
                byTwoClients,
                Is.Not.EqualTo(beforeAnyStep),
                "the steps moved the state, so the two hashes agreeing says something");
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

    // Every tick the world was seen at while it was asked and asked again, each once: one entry, 0, is a
    // world that stood still.
    private static int[] TheTicksAnsweredOver(ControlCaller client, int requests)
    {
        var seen = new int[requests];
        for (var request = 0; request < requests; request++)
        {
            using var read = JsonDocument.Parse(client.Call("world:tick", request + 1));
            seen[request] = read.RootElement.GetProperty("result").GetProperty("tick").GetInt32();
        }

        return [.. seen.Distinct()];
    }

    private static string Answered(int id, string result) =>
        FormattableString.Invariant($$"""{"jsonrpc":"2.0","id":{{id}},"result":{{result}}}""");

    // Alternating sends, nothing read in between, so the host is holding requests from both at once.
    private static void SendStepsInTurns(ControlCaller first, ControlCaller second, int each)
    {
        for (var turn = 1; turn <= each; turn++)
        {
            first.Send("world:step", FirstClient + turn);
            second.Send("world:step", SecondClient + turn);
        }
    }

    private static (int[] Ids, int[] Ticks) AnswersTo(ControlCaller client, int howMany)
    {
        var ids = new int[howMany];
        var ticks = new int[howMany];
        for (var answer = 0; answer < howMany; answer++)
        {
            using var read = JsonDocument.Parse(client.Receive());
            ids[answer] = read.RootElement.GetProperty("id").GetInt32();
            ticks[answer] = read.RootElement.GetProperty("result").GetProperty("tick").GetInt32();
        }

        return (ids, ticks);
    }

    private static int[] IdsOf(int client) => [.. Enumerable.Range(client + 1, StepsEach)];

    private static string StateHashOf(ControlCaller client)
    {
        using var hashed = JsonDocument.Parse(client.Call("world:state-hash", id: int.MaxValue - 1));
        return hashed.RootElement.GetProperty("result").GetProperty("stateHash").GetString()!;
    }

    private static string TokenOf(string runFolder)
    {
        using var file = JsonDocument.Parse(ControlCaller.ConnectionFileIn(runFolder));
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

    private Serving StartServing(string scenario) => StartServing(scenario, ModuleCatalog.OfTheEngine);

    private Serving StartServing(string scenario, ModuleCatalog catalog) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(Now), catalog);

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

        private Serving(string[] options, TimeProvider time, ModuleCatalog catalog) =>
            _thread = new Thread(() =>
                _exitCode = Program.Run(options, _written, _problems, time, catalog))
            {
                IsBackground = true,
                Name = "econ serve under test",
            };

        /// <summary>The run folder this serve wrote its connection file into.</summary>
        public string Folder { get; private set; } = string.Empty;

        public string Problems => _problems.ToString();

        public static Serving Start(string[] options, RunsFolder runs, TimeProvider time, ModuleCatalog catalog)
        {
            // The run folders that were there already: a second serve in the same runs folder has to find
            // the run it started itself, not the one a serve before it left behind.
            var before = runs.Runs().ToHashSet(StringComparer.Ordinal);
            var serving = new Serving(options, time, catalog);
            serving._thread.Start();
            serving.Folder = serving.WaitForTheConnectionFile(runs, before);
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

        private string WaitForTheConnectionFile(RunsFolder runs, HashSet<string> before)
        {
            string? folder = null;
            if (!SpinWait.SpinUntil(() => (folder = TheServedFolderIn(runs, before)) is not null, Patience))
            {
                throw new TimeoutException($"econ serve wrote no connection file. It said: {_problems}");
            }

            return folder!;
        }

        private static string? TheServedFolderIn(RunsFolder runs, HashSet<string> before) =>
            runs.Runs().FirstOrDefault(
                run => !before.Contains(run) && File.Exists(Path.Combine(run, ConnectionFile.Name)));
    }
}
