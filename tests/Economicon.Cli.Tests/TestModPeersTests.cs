// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod reaching the peered run (goal.md, "A mod can use it"): every scenario the stand-in mod ships, found
/// beside its assembly rather than listed here, played as 2 and as 4 peers of one game with every checkpoint
/// compared; the mod's own command type submitted from two player slots and applied in the same order on
/// every peer; and a peer whose catalog holds the mod at another version refused before a tick runs. All of
/// it goes through the engine's public API alone - the one entry point a host calls and the peer group a game
/// builds itself - with the mod's modules handed in through the catalog.
/// </summary>
/// <remarks>Every test that starts peers is slow-tier, as every multi-peer run in this goal is.</remarks>
public class TestModPeersTests
{
    private const int Ok = 0;
    private const int EngineError = 3;
    private const string OneThread = "1";

    // The delay a peered run orders turns at, and the slots the mod's own scenario plays: two players, which
    // is what "from two player slots" needs of the group.
    private const int TurnDelay = 2;
    private const int SlotsTheModPlays = 2;

    // Ticks enough for every slot's commands to reach the world past the turn delay, and the lanes the two
    // slots send their crates down: the lane the mod's own system fills is neither, so what a slot sent is
    // what a lane holds.
    private const int Ticks = 5;
    private const int TheLaneOfTheFirstSlot = 1;
    private const int TheLaneOfTheSecondSlot = 2;
    private const long CratesASlotSendsATick = 1;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 20, 0, 0, TimeSpan.Zero);

    // The peer counts every scenario the mod ships is played as (goal.md, "A mod can use it").
    private static readonly int[] PeerCountsTheGoalNames = [2, 4];

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    /// <summary>
    /// The guard of the case source below: the mod's scenarios are found where the mod ships them, so a
    /// source that found none fails here instead of passing as an empty sweep.
    /// </summary>
    [Test]
    public void TheScenariosTheModShips_AreFoundBesideTheModsAssembly()
    {
        Assert.That(TheScenariosTheModShips(), Is.Not.Empty);
    }

    /// <summary>
    /// Every scenario the mod ships, played as 2 and as 4 peers: the run passes, every checkpoint of it was
    /// compared peer by peer and none differed, and every peer answered the file's claims the same way.
    /// </summary>
    [Category("Slow")]
    [TestCaseSource(nameof(TheModsScenariosAsTwoAndFourPeers))]
    public void Run_WithAScenarioTheModShips_AsPeers_AgreesAtEveryCheckpoint(string scenario, int peers)
    {
        var exitCode = Run(
            ["run", scenario, "--peers", peers.ToString(CultureInfo.InvariantCulture), "--json"],
            TheModsCatalog(),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(Ok), error);
        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(summary.GetProperty("peers").GetInt32(), Is.EqualTo(peers));
            Assert.That(summary.GetProperty("checkpointsCompared").GetInt32(), Is.Positive);
            Assert.That(summary.GetProperty("checkpointsAgreed").GetBoolean(), Is.True);
            Assert.That(summary.GetProperty("mismatches").GetArrayLength(), Is.Zero);
            Assert.That(summary.GetProperty("ticksRun").GetInt64(), Is.EqualTo(summary.GetProperty("ticks").GetInt64()));
            Assert.That(ClaimsFailedPerPeer(summary), Is.All.Zero);
            Assert.That(ClaimsFailedPerPeer(summary), Has.Length.EqualTo(peers));
        });
    }

    /// <summary>
    /// The mod's own command type submitted from both player slots, through the peer group a game builds
    /// itself: every peer logged the same commands in the same order, so each applied the other slot's
    /// dispatch where the slot's own peer did.
    /// </summary>
    [Category("Slow")]
    [TestCase(2)]
    [TestCase(4)]
    public void TryAdvance_WithTheModsCommandsFromTwoSlots_AppliesThemInTheSameOrderOnEveryPeer(int peerCount)
    {
        using var peers = new ModPeers(peerCount);

        DispatchFromBothSlots(peers);

        var logged = peers.CommandsLoggedByEveryPeer();
        Assert.That(logged[PeerGroup.OrderingPeer], Is.Not.Empty);
        Assert.That(logged, Is.All.EqualTo(logged[PeerGroup.OrderingPeer]));
    }

    /// <summary>
    /// The same commands leaving every peer the same world: the hash trail of each peer, store by store and
    /// tick by tick, is the ordering peer's, and the mod's own lanes hold what both slots sent.
    /// </summary>
    [Category("Slow")]
    [TestCase(2)]
    [TestCase(4)]
    public void TryAdvance_WithTheModsCommandsFromTwoSlots_LeavesEveryPeerTheSameWorld(int peerCount)
    {
        using var peers = new ModPeers(peerCount);

        DispatchFromBothSlots(peers);

        var trails = peers.TrailOfEveryPeer();
        Assert.That(trails[PeerGroup.OrderingPeer], Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(trails, Is.All.EqualTo(trails[PeerGroup.OrderingPeer]));
            Assert.That(
                peers.DispatchedOnEveryPeer(TheLaneOfTheFirstSlot),
                Is.All.EqualTo(CratesTheSlotsGotThrough),
                "what the first slot sent is on the first slot's lane of every peer");
            Assert.That(
                peers.DispatchedOnEveryPeer(TheLaneOfTheSecondSlot),
                Is.All.EqualTo(CratesTheSlotsGotThrough),
                "and what the second slot sent is on its own lane of every peer");
        });
    }

    /// <summary>
    /// A peer whose catalog holds the mod at another version: the group refuses the start before a tick
    /// runs, and what it says names the mod and both versions, so a player reads which pack to change.
    /// </summary>
    [Category("Slow")]
    [Test]
    public void Run_WithAPeerHoldingTheModAtAnotherVersion_RefusesTheRun_NamingTheModAndBothVersions()
    {
        var exitCode = Run(
            ["run", TheScenarioOfTheModsStockroom, "--peers", "2", "--json"],
            TheModsCatalogDriftingInItsVersion(),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.Multiple(() =>
        {
            Assert.That(error, Does.Contain("Peer 1").And.Contain(StockroomModule.Named));
            Assert.That(error, Does.Contain(TheModsVersion).And.Contain(TheOtherVersion));
            Assert.That(output, Does.Contain("\"pass\":false").And.Contain(StockroomModule.Named));

            var refusal = JsonDocument.Parse(output).RootElement;
            var ofPeerZero = refusal.GetProperty("expectedContent").GetString();
            var ofTheOtherPeer = refusal.GetProperty("foundContent").GetString();
            Assert.That(refusal.GetProperty("what").GetString(), Is.EqualTo(ContentDifference.TheModuleList));
            Assert.That(ofPeerZero, Does.Contain("packs:").And.Contain("modules:").And.Contain("content 0x"));
            Assert.That(ofTheOtherPeer, Does.Contain("packs:").And.Contain("modules:").And.Contain("content 0x"));

            // Which of the two peers the drifting catalog handed the patched mod to is the run's business;
            // what the JSON must carry is the whole content of each, and they cannot be the same content.
            Assert.That(ofPeerZero + ofTheOtherPeer, Does.Contain(TheModsVersion).And.Contain(TheOtherVersion));
            Assert.That(ofPeerZero, Is.Not.EqualTo(ofTheOtherPeer));
        });
    }

    // Both slots dispatching a crate down a lane of their own before each tick, which is the mod's scripted
    // orders arriving from two players at once.
    private static void DispatchFromBothSlots(ModPeers peers)
    {
        for (var tick = 0; tick < Ticks; tick++)
        {
            peers.SendCrates(slot: 0, TheLaneOfTheFirstSlot);
            peers.SendCrates(slot: 1, TheLaneOfTheSecondSlot);
            Assert.That(peers.Group.TryAdvance(), Is.True, "the group waited on a turn it orders itself");
        }
    }

    // The crates a slot's lane holds when the run stops: a command submitted before a tick is ordered into
    // the turn one delay on, so the last dispatch of each slot is still on the way and never landed.
    private static long CratesTheSlotsGotThrough => CratesASlotSendsATick * (Ticks - TurnDelay + 1);

    // Every scenario the mod ships, crossed with the peer counts the goal names. The files are found beside
    // the mod's assembly, so a scenario the mod adds is played here without a test changing.
    private static IEnumerable<TestCaseData> TheModsScenariosAsTwoAndFourPeers() =>
        from scenario in TheScenariosTheModShips()
        from peers in PeerCountsTheGoalNames
        select new TestCaseData(scenario, peers)
            .SetArgDisplayNames(Path.GetFileNameWithoutExtension(scenario), peers + " peers");

    private static string[] TheScenariosTheModShips() => ModScenarios.Files();

    private static string TheScenarioOfTheModsStockroom =>
        Path.Combine(ModScenarios.Folder, "stockroom.json");

    private static ModuleCatalog TheModsCatalog() => ModScenarios.Catalog();

    /// <summary>
    /// A catalog that hands one of two peers the mod one patch on: it builds a module of its own for every
    /// world it is asked for, and one before those to read the mod's ID and version, so the version the
    /// scenario file names is still the mod's own and the difference is between the peers alone.
    /// </summary>
    private static ModuleCatalog TheModsCatalogDriftingInItsVersion()
    {
        var built = 0;
        return new ModuleCatalog(() => new StockroomModule
        {
            Version = built++ == TheDriftingInstance ? TheModsModule.Version with { Patch = 1 } : TheModsModule.Version,
        });
    }

    // The module instance the drifting catalog hands on at another version. Which peer of the two gets it is
    // the run's business; what the refusal must name is the mod, both versions and the peer that differs.
    private const int TheDriftingInstance = 2;

    private static StockroomModule TheModsModule { get; } = new();

    private static string TheModsVersion => TheModsModule.Version.ToString();

    private static string TheOtherVersion => (TheModsModule.Version with { Patch = 1 }).ToString();

    // How many of the file's claims each peer answered wrongly, peer by peer: a peered run reports every
    // peer's own claims, and a mod's file is claimed of all of them.
    private static int[] ClaimsFailedPerPeer(JsonElement summary) =>
        [.. summary.GetProperty("claims").EnumerateArray()
            .Select(peer => peer.GetProperty("claims").GetProperty("failed").GetInt32())];

    private int Run(string[] options, ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter(CultureInfo.InvariantCulture);
        using var problems = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = Program.Run(
            [.. options, "--runs", _runs.Path, "--threads", OneThread],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    /// <summary>
    /// A group of peers of the mod, built through the public API alone: one world of the mod's own modules
    /// per peer, each claiming the modules its world holds, each recording the commands its turns applied,
    /// and the group over them. This is the call a game or a mod makes to run its own in-process peers.
    /// </summary>
    private sealed class ModPeers : IDisposable
    {
        private readonly ModWorld[] _peers;
        private readonly MemoryStream[] _logged;
        private readonly CommandLogWriter[] _logs;

        internal ModPeers(int peerCount)
        {
            _peers = new ModWorld[peerCount];
            _logged = new MemoryStream[peerCount];
            _logs = new CommandLogWriter[peerCount];
            var worlds = new World[peerCount];
            var claims = new ContentFingerprint[peerCount];
            for (var peer = 0; peer < peerCount; peer++)
            {
                _peers[peer] = new ModWorld();
                worlds[peer] = _peers[peer].World;
                claims[peer] = ContentFingerprint.OfNoPacks(_peers[peer].Modules);
                _logged[peer] = new MemoryStream();
                _logs[peer] = new CommandLogWriter(
                    _logged[peer],
                    [DispatchModule.Dispatch],
                    PlaySessionBuilder.DefaultCommandPayloadByteLimit,
                    CommandLogWriter.DefaultBufferByteCapacity);
            }

            Group = new PeerGroupBuilder(worlds)
            {
                SlotCount = SlotsTheModPlays,
                TurnDelay = TurnDelay,
                CommandTypes = [DispatchModule.Dispatch],
                Fingerprints = claims,
                CommandLogs = _logs,
            }.Build();
        }

        internal PeerGroup Group { get; }

        internal void SendCrates(int slot, int lane) =>
            Group.Submit(slot, DispatchModule.Dispatch, PayloadOf(new Dispatch(lane, CratesASlotSendsATick)));

        /// <summary>Every peer's commands as text, the ordering peer's first: the log is the order.</summary>
        internal string[][] CommandsLoggedByEveryPeer()
        {
            var read = new string[_peers.Length][];
            for (var peer = 0; peer < read.Length; peer++)
            {
                _logs[peer].Dispose();
                read[peer] = CommandsLoggedIn(_logged[peer].ToArray());
            }

            return read;
        }

        /// <summary>Every peer's hash trail as text: its tick, its store and its hash, entry by entry.</summary>
        internal string[][] TrailOfEveryPeer()
        {
            var trails = new string[_peers.Length][];
            for (var peer = 0; peer < trails.Length; peer++)
            {
                var trail = _peers[peer].World.HashTrail;
                trails[peer] = new string[trail.Count];
                for (var entry = 0; entry < trail.Count; entry++)
                {
                    var (tick, store, hash) = trail[entry];
                    trails[peer][entry] = string.Create(
                        CultureInfo.InvariantCulture, $"tick {tick} {store} {hash:x16}");
                }
            }

            return trails;
        }

        /// <summary>What every peer's own desk holds on <paramref name="lane"/>.</summary>
        internal long[] DispatchedOnEveryPeer(int lane) => [.. _peers.Select(peer => peer.Dispatched(lane))];

        public void Dispose()
        {
            for (var peer = 0; peer < _peers.Length; peer++)
            {
                _logs[peer].Dispose();
                _logged[peer].Dispose();
                _peers[peer].Dispose();
            }
        }

        private static byte[] PayloadOf(in Dispatch dispatch)
        {
            var writer = new ByteWriter(Dispatch.ByteCount);
            Dispatch.Write(writer, in dispatch);
            return writer.Written.ToArray();
        }

        private static string[] CommandsLoggedIn(byte[] log)
        {
            var read = new List<string>();
            var reader = new CommandLogReader(log);
            while (reader.TryReadNext(out var command))
            {
                read.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                    + $"{command.Type} payload {Convert.ToHexString(command.Payload)}"));
            }

            return [.. read];
        }
    }
}
