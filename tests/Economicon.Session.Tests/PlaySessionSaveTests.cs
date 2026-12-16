// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Persistence;
using Economicon.Persistence.Tests;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What a session hands to a save and takes back from one: the sequence numbers its slots are up to, the
/// turn it was sent and has not run, and the commands it was sent for ticks that have not come.
/// </summary>
public class PlaySessionSaveTests
{
    private const int FewTicks = 3;
    private const int Slots = 2;
    private const int TurnDelay = 2;
    private const int ManyTicks = 300;

    // The list test of m2-snapshots, carried through a save and a load of a world that was being played:
    // every piece of state outside the stores comes back, and so does every piece the session keeps outside
    // the world. The bug it catches is a save that leaves one of them behind - a sequence number, the turn,
    // or a command already sent for a tick that has not come - which the stores' bytes alone would not show.
    [Test]
    public void RestoreFrom_TheStateOfASessionThatWasPlayingTheWorld_GivesBackEveryPieceOutsideTheStores()
    {
        using var playing = new WorldHost();
        var world = playing.Build(new OrdersModule());
        var session = Plays.Loopback(world, slotCount: Slots, turnDelay: TurnDelay);
        Plays.PostAndRun(session, FewTicks);

        using var loading = new WorldHost();
        var (loadedWorld, loaded) = Reloaded(world, session, loading);

        Assert.Multiple(() =>
        {
            Assert.That(
                WorldLook.EveryPieceOutsideTheStores(loadedWorld),
                Is.EqualTo(WorldLook.EveryPieceOutsideTheStores(world)),
                "every piece of world state outside the stores");
            Assert.That(
                WorldLook.HexOfTheStores(loadedWorld),
                Is.EqualTo(WorldLook.HexOfTheStores(world)),
                "every store's bytes");
            Assert.That(
                Plays.EveryPieceOfTheSession(loaded),
                Is.EqualTo(Plays.EveryPieceOfTheSession(session)),
                "every piece of session state outside the world");
        });
    }

    // goal.md's case: the save is taken while a command the session was sent is still waiting for its own
    // tick. The bug it catches is a save that drops it, which leaves the loaded world one command short at
    // that tick and so on a different state from the run it was saved out of.
    [Test]
    public void TryAdvance_AfterALoadTakenWithACommandSentForALaterTick_AppliesItAtThatTick()
    {
        using var playing = new WorldHost();
        var world = playing.Build(new OrdersModule());
        var session = Plays.Loopback(world, slotCount: Slots, turnDelay: TurnDelay);
        Plays.Run(session, ManyTicks);
        Plays.Post(session, slot: 0, row: 1, amount: 5);
        Plays.Run(session, 1);
        Assert.That(world.Tick, Is.EqualTo(ManyTicks + 1), "the command was sent for the tick after this one");
        using var loading = new WorldHost();
        var (loadedWorld, loaded) = Reloaded(world, session, loading);

        Plays.Run(loaded, 1);
        Plays.Run(session, 1);

        Assert.Multiple(() =>
        {
            Assert.That(loadedWorld.Tick, Is.EqualTo(ManyTicks + 2));
            Assert.That(
                WorldLook.HexOfTheStores(loadedWorld),
                Is.EqualTo(WorldLook.HexOfTheStores(world)),
                "the command applied at its own tick in both worlds");
            Assert.That(
                WorldLook.StateHashOf(loadedWorld),
                Is.EqualTo(WorldLook.StateHashOf(world)),
                "the same state hash after the tick the command was for");
        });
    }

    // A session that has gathered the turn of the tick it has not yet run has state no save can hold: that
    // turn is on the wire, and a load gives the peer that gathers back the tick before the world's, so it
    // would gather and send the same tick a second time. The bug it catches is a save taken there, which
    // puts a duplicate turn on the wire and so diverges the peers.
    [Test]
    public void StateToSave_OfASessionThatGatheredTheTurnOfTheTickItHasNotRun_RefusesToSave()
    {
        using var playing = new WorldHost();
        var world = playing.Build(new OrdersModule());
        var network = Plays.Network(peerCount: 2);
        var session = Plays.Builder(world, network.PeerAt(0), slotCount: Slots, turnDelay: TurnDelay).Build();
        // A turn for a tick this session is not on: it is gathered for tick 0 first and refused after, which
        // is where a session sits with a turn gathered for the tick the world has not run.
        network.PeerAt(1).Send(0, Plays.TurnMessage(tick: 1, (Slot: 0, Sequence: 0)));
        Assert.Throws<ByteFormatException>(() => session.TryAdvance(), "the turn of another tick is refused");
        Assert.That(session.LastGatheredTurnTick, Is.EqualTo(session.Tick), "gathered the tick it has not run");

        Assert.That(
            () => session.StateToSave(),
            Throws.InvalidOperationException.With.Message.Contains("gathered"));
    }

    // A save is a file, so what it says about the session is untrusted: a save of a session of other slots
    // would otherwise be taken back as this session's sequence numbers, which is a world playing on with
    // numbers no slot of it is at.
    [Test]
    public void RestoreFrom_ASaveTakenOfASessionOfOtherSlots_Refuses()
    {
        using var host = new WorldHost();
        var session = Plays.Loopback(host.Build(new OrdersModule()), slotCount: Slots, turnDelay: TurnDelay);

        Assert.That(
            () => session.RestoreFrom(new SaveSession(new long[Slots + 1], [])),
            Throws.InvalidOperationException.With.Message.Contains("slots"));
    }

    // The same for a command a save holds: it is judged the way a peer's is, and the save is judged whole
    // before any of it is taken. The bug it catches is a half-taken save - the sequence numbers of the file
    // over a pile that is partly this run's and partly the file's - which plays on and diverges the peers.
    [Test]
    public void RestoreFrom_ASaveWhoseCommandTargetsATickThisSessionCannotGather_RefusesAndTakesNoneOfIt()
    {
        using var playing = new WorldHost();
        var world = playing.Build(new OrdersModule());
        var session = Plays.Loopback(world, slotCount: Slots, turnDelay: TurnDelay);
        Plays.PostAndRun(session, FewTicks);
        var before = Plays.EveryPieceOfTheSession(session);

        var saved = new SaveSession(new long[Slots], []);
        saved.Add(new Command(
            Plays.PostType, playerSlot: 0, targetTick: FewTicks + TurnDelay + 5, sequence: 0, []));

        Assert.Multiple(() =>
        {
            Assert.That(
                () => session.RestoreFrom(saved),
                Throws.TypeOf<ByteFormatException>().With.Message.Contains("furthest tick a command can reach"));
            Assert.That(
                Plays.EveryPieceOfTheSession(session),
                Is.EqualTo(before),
                "every piece of the session, as the refused save found it");
        });
    }

    private static (World World, PlaySession Session) Reloaded(World world, PlaySession session, WorldHost host)
    {
        var bytes = new MemoryStream();
        SaveWriter.Write(bytes, new SaveContents
        {
            Snapshot = WorldSnapshot.Of(world),
            Modules = ModulesOf(world),
            Stores = SavedStoreVersion.AllOf(world),
            Session = session.StateToSave(),
        });

        var into = host.Build(new OrdersModule());
        var load = new SaveLoad(new MemoryStream(bytes.ToArray()), into, new SaveReadLimits());
        load.ReadTheSave();
        var save = load.RestoreTheWorld();
        var restored = Plays.Loopback(into, slotCount: Slots, turnDelay: TurnDelay);
        restored.RestoreFrom(save.Session!);
        return (into, restored);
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
