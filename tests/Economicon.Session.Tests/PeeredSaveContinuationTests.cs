// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// A game of several peers saved mid-play and carried on from the save: every peer loads the save of its own
/// world and session, the game plays on, and the peers hold the same worlds at every checkpoint and end on
/// the state the uninterrupted run ends on. It is the path a host takes when a multiplayer game is saved and
/// resumed, and no test of the children this epic accepts crosses the peers and a save at once
/// (work/m2-tooling-acceptance/progress.md, T3).
/// </summary>
[TestFixture]
internal sealed class PeeredSaveContinuationTests
{
    private const int PeerCount = 4;
    private const int Slots = 4;
    private const int TurnDelay = 2;
    private const int Checkpoint = 50;
    private const long SavedAt = 1_000;
    private const long RunTo = 3_000;

    // The bug it catches is a load that gives the peers worlds or sessions that differ - a dropped kept
    // command, a sequence number, the turn that was waiting - which no single-peer load test sees: the peers
    // then gather or apply different commands and part from each other and from the run they came out of.
    // The save tick is the tick a dropped kept command shows in, so its checkpoint is compared too, and the
    // commands every peer applied from that tick on are compared against the run the save came out of: a
    // command pending for the save tick that the load drops is lost on every peer alike, and the ledger's
    // rows read the same again a tick later, so neither the later checkpoints nor the state they end on
    // would show it.
    [Test]
    public void Scenario_FourPeersCarryingOnFromASaveOfEveryPeer_AgreeAndEndOnTheUninterruptedRunsState()
    {
        using var played = new PeeredGame();
        played.PlayTo(SavedAt);
        var saves = played.Saves();
        played.PlayTo(RunTo);

        using var loaded = new PeeredGame(saves);
        loaded.PlayTo(RunTo);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Group.Mismatches, Is.Empty, "the peers of the loaded game drifted");
            Assert.That(
                loaded.Group.CheckpointsCompared,
                Is.EqualTo((RunTo - SavedAt) / Checkpoint),
                "every checkpoint of the ticks after the save was compared");
            Assert.That(
                TrailFrom(loaded.Worlds[PeerGroup.OrderingPeer], SavedAt),
                Is.EqualTo(TrailFrom(played.Worlds[PeerGroup.OrderingPeer], SavedAt)),
                "the loaded game ran other ticks than the run it was saved out of");
        });
        for (var peer = 0; peer < PeerCount; peer++)
        {
            Assert.That(
                loaded.CommandsAppliedFrom(peer, SavedAt),
                Is.EqualTo(played.CommandsAppliedFrom(peer, SavedAt)),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"peer {peer} applied other commands than the run it was saved out of"));
            Assert.That(
                loaded.Worlds[peer].StateHashNow(),
                Is.EqualTo(played.Worlds[peer].StateHashNow()),
                string.Create(CultureInfo.InvariantCulture, $"peer {peer} ended on another state"));
        }
    }

    // The checkpoints of the save tick and the ticks after it, as lines of text: the loaded worlds are built
    // empty and record the save tick as the first tick they run, so their trail holds those ticks alone and
    // the run it is compared against holds the whole game.
    private static string[] TrailFrom(World world, long tick)
    {
        var checkpoints = new List<string>();
        for (var at = 0; at < world.HashTrail.Count; at++)
        {
            var (ran, store, hash) = world.HashTrail[at];
            if (ran >= tick)
            {
                checkpoints.Add(string.Create(CultureInfo.InvariantCulture, $"tick {ran} {store} {hash:x16}"));
            }
        }

        return [.. checkpoints];
    }

    private static IReadOnlyList<IModule>[] OneOrdersModulePerPeer()
    {
        var modules = new IReadOnlyList<IModule>[PeerCount];
        for (var peer = 0; peer < PeerCount; peer++)
        {
            modules[peer] = [new OrdersModule()];
        }

        return modules;
    }

    // The peers of one game, each playing a world of its own: built empty, or each world and session
    // restored from the save of the peer it belongs to, which is how a host brings a game back.
    private sealed class PeeredGame : IDisposable
    {
        private readonly WorldHost[] _hosts = new WorldHost[PeerCount];
        private readonly MemoryStream[] _logged = new MemoryStream[PeerCount];
        private readonly CommandLogWriter[] _logs = new CommandLogWriter[PeerCount];

        internal PeeredGame(byte[][]? saves = null)
        {
            Worlds = new World[PeerCount];
            try
            {
                var sessions = saves is null ? null : new SaveSession[PeerCount];
                for (var peer = 0; peer < PeerCount; peer++)
                {
                    _logged[peer] = new MemoryStream();
                    _logs[peer] = Plays.LogWriter(_logged[peer]);
                    _hosts[peer] = new WorldHost { CheckpointInterval = Checkpoint };
                    Worlds[peer] = _hosts[peer].Build(new OrdersModule());
                    if (saves is not null)
                    {
                        var load = new SaveLoad(
                            new MemoryStream(saves[peer]), Worlds[peer], new SaveReadLimits());
                        load.ReadTheSave();
                        sessions![peer] = load.RestoreTheWorld().Session!;
                    }
                }

                Group = new PeerGroupBuilder(Worlds)
                {
                    SlotCount = Slots,
                    TurnDelay = TurnDelay,
                    CommandTypes = [Plays.PostType],
                    Fingerprints = Plays.FingerprintsOf(OneOrdersModulePerPeer()),
                    CommandLogs = _logs,
                }.Build();

                for (var peer = 0; sessions is not null && peer < PeerCount; peer++)
                {
                    Group.PeerAt(peer).RestoreFrom(sessions[peer]);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal World[] Worlds { get; }

        internal PeerGroup Group { get; }

        // One order from every slot before each tick, so every peer submits and the turn of each tick
        // carries commands of all four of them.
        internal void PlayTo(long tick)
        {
            while (Worlds[PeerGroup.OrderingPeer].Tick < tick)
            {
                for (var slot = 0; slot < Slots; slot++)
                {
                    Group.Submit(slot, Plays.PostType, Plays.PayloadOf(new Order(slot, slot + 1)));
                }

                Assert.That(Group.TryAdvance(), Is.True, "the turn of a tick of the game did not arrive");
            }
        }

        // The save of every peer: its world and the state of its own session, as a host writes them.
        internal byte[][] Saves()
        {
            var saves = new byte[PeerCount][];
            for (var peer = 0; peer < PeerCount; peer++)
            {
                var bytes = new MemoryStream();
                SaveWriter.Write(bytes, new SaveContents
                {
                    Snapshot = WorldSnapshot.Of(Worlds[peer]),
                    Modules = ModulesOf(Worlds[peer]),
                    Stores = SavedStoreVersion.AllOf(Worlds[peer]),
                    Session = Group.PeerAt(peer).StateToSave(),
                });
                saves[peer] = bytes.ToArray();
            }

            return saves;
        }

        /// <summary>
        /// The commands every tick from <paramref name="tick"/> on applied on <paramref name="peer"/>, in the
        /// order it applied them, read back out of the log that peer recorded.
        /// </summary>
        internal string[] CommandsAppliedFrom(int peer, long tick)
        {
            _logs[peer].Flush();
            return Plays.CommandsLoggedIn(_logged[peer].ToArray(), tick);
        }

        public void Dispose()
        {
            foreach (var log in _logs)
            {
                log?.Dispose();
            }

            foreach (var stream in _logged)
            {
                stream?.Dispose();
            }

            foreach (var host in _hosts)
            {
                host?.Dispose();
            }
        }

        private static SavedModule[] ModulesOf(World world)
        {
            var modules = new SavedModule[world.ModuleCount];
            for (var order = 0; order < modules.Length; order++)
            {
                modules[order] = new SavedModule(world.ModuleIdAt(order), world.ModuleVersionAt(order));
            }

            return modules;
        }
    }
}
