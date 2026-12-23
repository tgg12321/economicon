// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Session;
using NUnit.Framework;
using TestMod;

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

    // Requests enough that the host went round its loop a dozen times, each a round trip through two
    // threads and far longer than a tick of this scenario (microseconds): a world answering 0 to every one
    // of them is a world nothing is advancing. Counted rather than timed, so the test asks the same of a
    // busy machine as of an idle one.
    private const int RequestsEnoughForATickToHaveRun = 12;

    // Far enough ahead of a paused world that no step of these tests could have reached it by itself, and
    // few enough ticks that running them is no slower than a step is.
    private const int RunToTick = 5;

    // What a snapshot of one of these worlds is read back within: both are far above the few kilobytes a
    // test world takes, so a limit is never what a read of one fails on.
    private const int MaxChunkBytes = 1 << 20;
    private const int MaxUncompressedBytes = 1 << 20;

    // A pack:name no module of this world registered a store under.
    private const string NoSuchStore = "testmod:no-such-store";

    // What a picture read back holds a pixel: red, green, blue and an alpha every pixel of a field image has
    // at the full (PngImage).
    private const int BytesAPixelRead = 4;
    private const byte Opaque = 255;

    // Ticks of heating before the floor is drawn: enough that the stove's own cell and the far corner are
    // not the same warmth, so a picture that coloured every cell alike would not pass for this one.
    private const int TicksOfHeating = 2;

    // Where the sequence of requests below leaves the world: past the tick the floor is hashed at
    // (FloorModule.HashedEvery is 4), so the hash it ends on is one the ticks really reached.
    private const int TicksOfTheSequence = 6;

    // A tick the world has gone by once it has run to RunToTick.
    private const int ATickGoneBy = 2;

    // The only tick a world nothing has stepped was ever seen at.
    private static readonly int[] TickZeroAlone = [0];

    // Steps enough that an answer meant for one client, or a tick run twice, cannot pass as the right one,
    // and few enough that the whole exchange stays well inside a fast test.
    private const int StepsEach = 3;

    // Request ids a client picks itself; these two bands say at a glance which client an answer belongs to.
    private const int FirstClient = 10;
    private const int SecondClient = 20;

    // A world with a grid store, which a picture is drawn from: the stand-in mod's floor, registered with a
    // width and a height through the public API as any mod's grid store is (testmods/TestMod, FloorModule).
    private const string FloorWorld = """
        {
          "formatVersion": 2,
          "name": "test:workshop-floor",
          "modules": [{ "id": "testmod:workshop-floor", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    // A world whose grid store holds a column of decimal numbers, filled at registration through the public
    // module API as a mod's would be (PriceMapModule).
    private const string PriceMapWorld = """
        {
          "formatVersion": 2,
          "name": "test:price-map",
          "modules": [{ "id": "pricemap:prices", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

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
            first = ControlCaller.TokenOf(serving.Folder);
        }

        using var second = StartServing(path);

        Assert.That(ControlCaller.TokenOf(second.Folder), Is.Not.EqualTo(first));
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

    // A run-to is how an agent gets a world to the tick it wants to look at without sending a step a tick,
    // so the tick it answers is the one it was asked for and not one more or one less.
    [Test]
    public void RunTo_ATickAheadOfTheWorld_RunsItOnToThatTickAndAnswersIt()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        var ran = client.Call("world:run-to", arguments: TheTick(RunToTick));

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Answered(1, $$"""{"tick":{{RunToTick}}}""")));
            Assert.That(client.Call("world:tick", id: 2), Is.EqualTo(Answered(2, $$"""{"tick":{{RunToTick}}}""")));
        });
    }

    // The world the request names is where it already is: the answer says so and nothing ran, which is what
    // lets a script ask for a tick it may already have reached.
    [Test]
    public void RunTo_TheTickTheWorldIsAt_AnswersThatTickAndRunsNothing()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        _ = client.Call("world:run-to", arguments: TheTick(RunToTick));
        var again = client.Call("world:run-to", id: 2, arguments: TheTick(RunToTick));

        Assert.That(again, Is.EqualTo(Answered(2, $$"""{"tick":{{RunToTick}}}""")));
    }

    // A world runs forward only: a tick behind it could be reached only by building the world again, so the
    // request is refused and the world is left where it was rather than run on by mistake.
    [Test]
    public void RunTo_ATickTheWorldIsPast_IsRefused_AndLeavesTheWorldWhereItWas()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        _ = client.Call("world:run-to", arguments: TheTick(RunToTick));
        using var refused = JsonDocument.Parse(client.Call("world:run-to", id: 2, arguments: TheTick(ATickGoneBy)));

        Assert.Multiple(() =>
        {
            Assert.That(
                refused.RootElement.GetProperty("error").GetProperty("message").GetString(),
                Does.Contain(ATickGoneBy.ToString(CultureInfo.InvariantCulture))
                    .And.Contain(RunToTick.ToString(CultureInfo.InvariantCulture)));
            Assert.That(client.Call("world:tick", id: 3), Is.EqualTo(Answered(3, $$"""{"tick":{{RunToTick}}}""")));
        });
    }

    // Any client may send a request, so a run-to that names no tick is answered with what was wrong with it
    // and not with a world that moved somewhere nobody asked for.
    [Test]
    public void RunTo_WithNoTickNamed_IsRefused_AndLeavesTheWorldWhereItWas()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        using var refused = JsonDocument.Parse(client.Call("world:run-to"));

        Assert.Multiple(() =>
        {
            Assert.That(
                refused.RootElement.GetProperty("error").GetProperty("message").GetString(),
                Does.Contain("tick"));
            Assert.That(client.Call("world:tick", id: 2), Is.EqualTo(Answered(2, """{"tick":0}""")));
        });
    }

    // A snapshot is how an agent keeps a world it can come back to, and the run folder is where everything
    // else about a run already is, so the answer names the file it wrote and what went into it.
    [Test]
    public void Snapshot_WritesTheWorldIntoTheRunFolder_AndAnswersWhereItIsAndWhatItHolds()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        _ = client.Call("world:run-to", arguments: TheTick(RunToTick));
        using var answered = JsonDocument.Parse(client.Call("world:snapshot", id: 2));

        var result = answered.RootElement.GetProperty("result");
        var path = result.GetProperty("path").GetString()!;
        using var saved = File.OpenRead(path);
        Assert.Multiple(() =>
        {
            Assert.That(result.GetProperty("tick").GetInt32(), Is.EqualTo(RunToTick));
            Assert.That(Path.GetDirectoryName(path), Is.EqualTo(serving.Folder));
            Assert.That(result.GetProperty("bytes").GetInt64(), Is.EqualTo(new FileInfo(path).Length));
            Assert.That(result.GetProperty("stores").GetInt32(), Is.GreaterThan(0), "the stores it holds");
            Assert.That(
                SavedWorld.ReadFrom(saved, MaxChunkBytes, MaxUncompressedBytes).Tick,
                Is.EqualTo(RunToTick),
                "the tick the snapshot can be read back at");
        });
    }

    // Two snapshots of one run are two worlds to come back to: a second one does not stand on the first.
    [Test]
    public void Snapshot_TakenAtTwoTicks_WritesTheTwoWorldsToTwoFiles()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        using var first = JsonDocument.Parse(client.Call("world:snapshot"));
        _ = client.Call("world:run-to", id: 2, arguments: TheTick(RunToTick));
        using var second = JsonDocument.Parse(client.Call("world:snapshot", id: 3));

        Assert.Multiple(() =>
        {
            Assert.That(ThePathIn(second), Is.Not.EqualTo(ThePathIn(first)));
            Assert.That(File.Exists(ThePathIn(first)), Is.True, "the snapshot of the world as it started");
            Assert.That(File.Exists(ThePathIn(second)), Is.True, "the snapshot of the world it ran on to");
        });
    }

    // Grids can be pictures (.claude/rules/visibility.md): a client asks for one column of a grid store and
    // gets a picture of the world's own cells, with the scale that says what its colours stand for.
    [Test]
    public void FieldImage_OfAGridStoresColumn_DrawsItsCellsIntoTheRunFolder_AndAnswersTheScaleBesideIt()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(FloorWorld), TheMod);
        using var client = ControlCaller.ConnectTo(serving.Folder);

        _ = client.Call("world:run-to", arguments: TheTick(TicksOfHeating));
        using var answered = JsonDocument.Parse(client.Call("world:field-image", id: 2, arguments: TheColumnOf(FloorModule.Floor.ToString(), FloorModule.WarmthColumn)));

        var result = answered.RootElement.GetProperty("result");
        var path = result.GetProperty("path").GetString()!;
        var drawn = new PngDecoder().Read(File.ReadAllBytes(path), path);
        var scale = result.GetProperty("image");
        var warmth = FloorModule.WarmthAfter(TicksOfHeating);
        Assert.Multiple(() =>
        {
            Assert.That(Path.GetDirectoryName(path), Is.EqualTo(serving.Folder));
            Assert.That(result.GetProperty("tick").GetInt32(), Is.EqualTo(TicksOfHeating));
            Assert.That(drawn.Width, Is.EqualTo(FloorModule.Width));
            Assert.That(drawn.Height, Is.EqualTo(FloorModule.Height));
            Assert.That(drawn.Pixels.ToArray(), Is.EqualTo(TheColoursOf(warmth)), "every cell of the floor");
            Assert.That(scale.GetProperty("store").GetString(), Is.EqualTo(FloorModule.Floor.ToString()));
            Assert.That(scale.GetProperty("column").GetInt32(), Is.EqualTo(FloorModule.WarmthColumn));
            Assert.That(scale.GetProperty("minimum").GetInt64(), Is.EqualTo(warmth.Min()));
            Assert.That(scale.GetProperty("maximum").GetInt64(), Is.EqualTo(warmth.Max()));
            Assert.That(scale.GetProperty("mapping").GetString(), Is.EqualTo(FieldRamp.Name));
        });
    }

    // A column of decimal numbers is drawn over the control API too, through the drawing the host hands the
    // engine: a client reads the picture and the decimal range of the cells beside it, down to the half
    // degree, which is a range no whole-number scale could have given it.
    [Test]
    public void FieldImage_OfAColumnOfDecimalNumbers_DrawsItsCells_AndAnswersTheirDecimalRange()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(PriceMapWorld), ThePriceMap);
        using var client = ControlCaller.ConnectTo(serving.Folder);

        using var answered = JsonDocument.Parse(client.Call(
            "world:field-image",
            arguments: TheColumnOf(PriceMapModule.Cells.ToString(), PriceMapModule.WarmthColumn)));

        var result = answered.RootElement.GetProperty("result");
        var path = result.GetProperty("path").GetString()!;
        var drawn = new PngDecoder().Read(File.ReadAllBytes(path), path);
        var scale = result.GetProperty("image");
        var cells = PriceMapModule.Width * PriceMapModule.Height;
        Assert.Multiple(() =>
        {
            Assert.That(drawn.Width, Is.EqualTo(PriceMapModule.Width));
            Assert.That(drawn.Height, Is.EqualTo(PriceMapModule.Height));
            Assert.That(scale.GetProperty("elementType").GetString(), Is.EqualTo("double"));
            Assert.That(scale.GetProperty("minimum").GetDouble(), Is.EqualTo(PriceMapModule.WarmthOf(0)));
            Assert.That(scale.GetProperty("maximum").GetDouble(), Is.EqualTo(PriceMapModule.WarmthOf(cells - 1)));
            Assert.That(scale.GetProperty("notANumberCells").GetInt32(), Is.Zero);
            Assert.That(scale.GetProperty("infiniteCells").GetInt32(), Is.Zero);
            Assert.That(scale.GetProperty("mapping").GetString(), Is.EqualTo(FieldRamp.Name));
        });
    }

    // A store a world has not, or one that is no grid, is the client's mistake and not the world's: it is
    // told which store it asked for, and the serve goes on holding a world that drew nothing.
    [Test]
    public void FieldImage_OfAStoreTheWorldHasNot_IsRefused_AndDrawsNothing()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(FloorWorld), TheMod);
        using var client = ControlCaller.ConnectTo(serving.Folder);

        using var refused = JsonDocument.Parse(
            client.Call("world:field-image", arguments: TheColumnOf(NoSuchStore, FloorModule.WarmthColumn)));

        Assert.Multiple(() =>
        {
            Assert.That(
                refused.RootElement.GetProperty("error").GetProperty("message").GetString(),
                Does.Contain(NoSuchStore));
            Assert.That(Directory.GetFiles(serving.Folder, "*.png"), Is.Empty, "the pictures it drew");
            Assert.That(client.Call("world:tick", id: 2), Is.EqualTo(Answered(2, """{"tick":0}""")));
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

    // What a control client is for: a sequence of requests drives a world the same way twice, on this machine
    // and on anyone else's. Looking at a world must not change it, so the snapshots and the picture in the
    // sequence leave the same state behind as the steps and run-tos alone.
    [Test]
    public void TheSameSequenceOfRequests_SentToTwoServes_LeavesBothWorldsAtTheSameStateHash()
    {
        using var scenarios = ScenarioFolder.Create();
        var scenario = scenarios.Write(FloorWorld);

        var (hashOfTheFirst, tickOfTheFirst) = TheStateAfterTheSequence(scenario);
        var (hashOfTheSecond, _) = TheStateAfterTheSequence(scenario);

        using var untouched = StartServing(scenario, TheMod);
        using var looking = ControlCaller.ConnectTo(untouched.Folder);
        var beforeAnything = StateHashOf(looking);
        Assert.Multiple(() =>
        {
            Assert.That(hashOfTheSecond, Is.EqualTo(hashOfTheFirst));
            Assert.That(tickOfTheFirst, Is.EqualTo(TicksOfTheSequence), "the tick the sequence left the world at");
            Assert.That(
                hashOfTheFirst,
                Is.Not.EqualTo(beforeAnything),
                "the sequence moved the state, so the two hashes agreeing says something");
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
                () => ControlClient.ConnectTo(address, "whatever", millisecondsToWait: 250),
                Throws.Exception,
                "nothing answers at the address any more");
        });
    }

    [Test]
    public void Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole()
    {
        // Longer than a pipe holds, so the host is still writing the answer, which names the method back,
        // until this client reads it: longer than the serve gives a client that is waiting for nothing.
        var unknownMethod = new string('m', 32 * 1024);
        var readsLate = TimeSpan.FromMilliseconds(400);
        using var scenarios = ScenarioFolder.Create();
        var serving = StartServing(scenarios.Write(DiagLoad));
        using var slow = ControlCaller.ConnectTo(serving.Folder);
        slow.Send(unknownMethod, id: 1);

        using (var other = ControlCaller.ConnectTo(serving.Folder))
        {
            _ = other.Call("host:stop", id: 2);
        }

        // Over a loopback socket the answer fits the connection and the serve may end before it is read.
        _ = serving.EndsWithin(readsLate);
        var answer = slow.Receive();

        Assert.That(answer, Does.Contain(unknownMethod));
        Assert.That(serving.WaitForItToEnd(), Is.EqualTo(Ok));
    }

    // Every tick the world was seen at while it was asked and asked again, each once: one entry, 0, is a
    // world that stood still.
    private static int[] TheTicksAnsweredOver(ControlClient client, int requests)
    {
        var seen = new int[requests];
        for (var request = 0; request < requests; request++)
        {
            using var read = JsonDocument.Parse(client.Call("world:tick", request + 1));
            seen[request] = read.RootElement.GetProperty("result").GetProperty("tick").GetInt32();
        }

        return [.. seen.Distinct()];
    }

    // The arguments of a request naming one tick, as a client writes them.
    private static string TheTick(int tick) => FormattableString.Invariant($$"""{"tick":{{tick}}}""");

    // The arguments of a request naming one column of one store.
    private static string TheColumnOf(string store, int column) =>
        FormattableString.Invariant($$"""{"store":"{{store}}","column":{{column}}}""");

    // What the cells of a grid look like drawn, pixel by pixel through the public mapping: the colour of the
    // cell in row y * width + x, as four bytes, which is what a picture read back holds (PngImage).
    private static byte[] TheColoursOf(long[] cells)
    {
        var lowest = cells.Min();
        var highest = cells.Max();
        var pixels = new byte[cells.Length * BytesAPixelRead];
        for (var cell = 0; cell < cells.Length; cell++)
        {
            var colour = FieldRamp.ColourOf(cells[cell], lowest, highest);
            pixels[cell * BytesAPixelRead] = colour.Red;
            pixels[(cell * BytesAPixelRead) + 1] = colour.Green;
            pixels[(cell * BytesAPixelRead) + 2] = colour.Blue;
            pixels[(cell * BytesAPixelRead) + 3] = Opaque;
        }

        return pixels;
    }

    private static string ThePathIn(JsonDocument answered) =>
        answered.RootElement.GetProperty("result").GetProperty("path").GetString()!;

    private static string Answered(int id, string result) =>
        FormattableString.Invariant($$"""{"jsonrpc":"2.0","id":{{id}},"result":{{result}}}""");

    // Alternating sends, nothing read in between, so the host is holding requests from both at once.
    private static void SendStepsInTurns(ControlClient first, ControlClient second, int each)
    {
        for (var turn = 1; turn <= each; turn++)
        {
            first.Send("world:step", FirstClient + turn);
            second.Send("world:step", SecondClient + turn);
        }
    }

    private static (int[] Ids, int[] Ticks) AnswersTo(ControlClient client, int howMany)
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

    // One serve driven through the same sequence of requests: step, snapshot, run-to, a picture, step. The
    // world ends at TicksOfTheSequence, and the hash and the tick it ends at are what the caller compares.
    private (string Hash, int Tick) TheStateAfterTheSequence(string scenario)
    {
        using var serving = StartServing(scenario, TheMod);
        using var client = ControlCaller.ConnectTo(serving.Folder);

        _ = client.Call("world:step");
        _ = client.Call("world:snapshot", id: 2);
        _ = client.Call("world:run-to", id: 3, arguments: TheTick(TicksOfTheSequence - 1));
        _ = client.Call(
            "world:field-image",
            id: 4,
            arguments: TheColumnOf(FloorModule.Floor.ToString(), FloorModule.WarmthColumn));
        _ = client.Call("world:step", id: 5);
        _ = client.Call("world:snapshot", id: 6);

        using var answered = JsonDocument.Parse(client.Call("world:state-hash", id: 7));
        var result = answered.RootElement.GetProperty("result");
        return (result.GetProperty("stateHash").GetString()!, result.GetProperty("tick").GetInt32());
    }

    private static string StateHashOf(ControlClient client)
    {
        using var hashed = JsonDocument.Parse(client.Call("world:state-hash", id: int.MaxValue - 1));
        return hashed.RootElement.GetProperty("result").GetProperty("stateHash").GetString()!;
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

    private static ModuleCatalog TheMod => new(() => new FloorModule());

    private static ModuleCatalog ThePriceMap => new(() => new PriceMapModule());

    private Serving StartServing(string scenario) => StartServing(scenario, ModuleCatalog.OfTheEngine);

    private Serving StartServing(string scenario, ModuleCatalog catalog) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(Now), catalog);
}
