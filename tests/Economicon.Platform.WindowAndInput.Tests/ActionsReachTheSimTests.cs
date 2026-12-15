// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Net;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// The whole path from a key to the world: a pack binds a key to a mod's action, the host maps that action
/// to the mod's command type, the frame the key went down in submits one such command to a loopback session,
/// and the tick that session runs applies it to the mod's own store (principle 5, principle 6, design
/// section 4.7). Nothing of the sim is named on the presentation side of it: the host hands the pump's side
/// a submission and keeps the session to itself.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class ActionsReachTheSimTests
{
    private const string Title = "Economicon action to command test";
    private const int Width = 320;
    private const int Height = 180;

    // The mod's action, in the mod's own pack: which key gives it is the pack's business, and the pack a
    // test writes is where that is said.
    private const string DispatchCrates = "testmod:dispatch-crates";

    // The lane the bound action sends crates down, which is not the one the mod's own system fills, so what
    // the command did and what the mod did are told apart.
    private const int Lane = 2;

    private const long Crates = 3;

    // The one player of a one-player session, and how many ticks ahead its commands target (design
    // section 8): the next tick.
    private const int Slot = 0;
    private const int TurnDelay = 1;

    private static readonly NamespacedId Dispatch = new(DispatchCrates);

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndInjection()
    {
        OnlyInjectedPads.ShutOutThePadsTheMachineItselfHas();
        _app = new App(createGpuDevice: false, readGamepads: true);
        _window = new Window(_app, Title, Width, Height);
        _pump = new EventPump(_app);
        _injected = new InjectedInput(_window);
    }

    [OneTimeTearDown]
    public void DisposeTheWindowAndTheApp()
    {
        _window.Dispose();
        _app.Dispose();
    }

    [SetUp]
    public void LetGoOfEveryKeyAndDrainWhateverIsWaiting()
    {
        foreach (var key in Enum.GetValues<Key>())
        {
            if (_pump.Input.IsKeyHeld(key))
            {
                _injected.ReleaseKey(key);
            }
        }

        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void PressingTheBoundKey_SubmitsOneOfTheModsCommands_AndTheTickItTargetsAppliesItToTheModsStore()
    {
        using var played = new WorldInASession();

        _injected.PressKey(Key.Space);
        FrameOf(played);
        played.PlayOneTick();

        Assert.Multiple(() =>
        {
            Assert.That(played.CratesInLane(Lane), Is.EqualTo(Crates), "the command the key gave applied");
            Assert.That(
                played.CommandsRecorded(),
                Is.EqualTo([$"tick 0 slot 0 sequence 0 {DispatchModule.Dispatch} crates {Crates} down lane {Lane}"])
                    .AsCollection);
        });
    }

    [Test]
    public void HoldingTheBoundKey_SubmitsNoMoreCommands_AndTheLaneStaysWhereTheFirstTickLeftIt()
    {
        using var played = new WorldInASession();

        _injected.PressKey(Key.Space);
        FrameOf(played);
        played.PlayOneTick();

        // Three more frames with the key still down, each followed by the tick it would have targeted.
        FrameOf(played);
        played.PlayOneTick();
        FrameOf(played);
        played.PlayOneTick();
        FrameOf(played);
        played.PlayOneTick();

        Assert.Multiple(() =>
        {
            Assert.That(played.CratesInLane(Lane), Is.EqualTo(Crates), "holding the key gave no more commands");
            Assert.That(played.CommandsRecorded(), Has.Length.EqualTo(1));
        });
    }

    [Test]
    public void TheFrameTheKeyWentDownIn_ReadsBackAsJson_WithTheModsActionPressed()
    {
        using var played = new WorldInASession();

        _injected.PressKey(Key.Space);
        FrameOf(played);
        played.PlayOneTick();

        var frame = played.FrameAsJson(_pump.Input);
        TestContext.Out.WriteLine(frame);
        TestContext.Out.WriteLine(string.Join('\n', played.CommandsRecorded()));
        TestContext.Out.WriteLine(
            string.Create(CultureInfo.InvariantCulture, $"lane {Lane} holds {played.CratesInLane(Lane)} crates"));
        Assert.That(frame, Does.Contain($$"""{"id":"{{DispatchCrates}}","held":true,"pressed":true"""));
    }

    // One frame of a host's loop: pump, resolve the bindings, submit what was pressed.
    private void FrameOf(WorldInASession played)
    {
        _pump.NextFrame();
        played.Bindings.Resolve(_pump.Input);
        played.Commands.SubmitWhatWasPressed(played.Bindings);
    }

    // A world of the stand-in mod inside a loopback session of one player, with the pack that binds the
    // mod's action to a key and the host's map from that action to the mod's command type: what a game host
    // builds, in the order it builds it.
    private sealed class WorldInASession : IDisposable
    {
        private readonly JsonLinesLog _log = new(Stream.Null, world: 1, Microsoft.Extensions.Logging.LogLevel.Information);
        private readonly MetricSampler _metrics = new(capacity: 8);
        private readonly Economicon.Core.Jobs.JobScheduler _jobs = new(1);
        private readonly MemoryStream _commandLog = new();
        private readonly CommandLogWriter _recorded;
        private readonly World _world;
        private readonly PlaySession _session;
        private readonly BindingPack _pack;

        public WorldInASession()
        {
            _world = new WorldBuilder([new DispatchModule()])
            {
                Seed = new WorldSeed(20_261_211),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, capacity: 8),
                Jobs = _jobs,
                ChunkSize = 16,
                MaximumLiveEntityIds = 16,
                TimedTickCapacity = 1,
                CheckpointInterval = 1,
                HashTickCapacity = 64,
            }.Build();

            _recorded = new CommandLogWriter(
                _commandLog,
                [DispatchModule.Dispatch],
                PlaySessionBuilder.DefaultCommandPayloadByteLimit,
                CommandLogWriter.DefaultBufferByteCapacity);
            var network = new LoopbackNetwork(
                peerCount: 1,
                PlaySessionBuilder.DefaultMessageByteLimit,
                LoopbackNetwork.DefaultInboxByteCapacity);
            _session = new PlaySessionBuilder(_world, network.PeerAt(0))
            {
                SlotCount = 1,
                TurnDelay = TurnDelay,
                CommandTypes = [DispatchModule.Dispatch],
                CommandLog = _recorded,
            }.Build();

            _pack = BindingPack.Holding($$"""
                [
                  { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:dispatch-on-space",
                    "action": "{{DispatchCrates}}", "device": "keyboard", "input": "Space" }
                ]
                """);
            Bindings = new InputBindings();
            var load = _pack.LoadInto(Bindings);
            Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));

            // The one seam presentation has into the sim: the session's own command submission, for this
            // host's player slot. Nothing of the session crosses it.
            Commands = new ActionCommands(
                (type, payload) => _session.Submit(Slot, type, payload),
                PlaySessionBuilder.DefaultCommandPayloadByteLimit);
            Commands.Add(
                Dispatch,
                DispatchModule.Dispatch,
                static payload => TestMod.Dispatch.Write(payload, new Dispatch(Lane, Crates)));
        }

        public InputBindings Bindings { get; }

        public ActionCommands Commands { get; }

        public void PlayOneTick()
        {
            if (!_session.TryAdvance())
            {
                throw new InvalidOperationException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The session waited on the turn for tick {_session.Tick}, which it gathers itself."));
            }
        }

        /// <summary>How many crates have gone down <paramref name="lane"/> of the mod's desk.</summary>
        public long CratesInLane(int lane) =>
            ((TableStore)_world.GetStore(DispatchModule.Desk)).Read<long>(DispatchModule.CratesColumn)[lane];

        /// <summary>
        /// Every command the session recorded, each as one line: the tick it applied at, the slot and
        /// sequence it carried and what its payload said, read back off the session's own log.
        /// </summary>
        public string[] CommandsRecorded()
        {
            _recorded.Flush();
            var read = new List<string>();
            var reader = new CommandLogReader(_commandLog.ToArray());
            while (reader.TryReadNext(out var command))
            {
                var payload = new ByteReader(command.Payload);
                var dispatch = TestMod.Dispatch.Read(ref payload);
                read.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                    + $"{command.Type} crates {dispatch.Crates} down lane {dispatch.Lane}"));
            }

            return [.. read];
        }

        /// <summary>The frame's input state as one JSON line, with the bound actions in it.</summary>
        public string FrameAsJson(InputState input)
        {
            using var json = new MemoryStream();
            InputStateJson.Write(input, Bindings, json);
            return System.Text.Encoding.UTF8.GetString(json.ToArray());
        }

        public void Dispose()
        {
            _recorded.Dispose();
            _commandLog.Dispose();
            _pack.Dispose();
            _jobs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
        }
    }
}
