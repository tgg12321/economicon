// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A copy of a whole world taken between two ticks (design section 6): every store's byte form, the
/// <see cref="IdTable"/> that numbers those stores, and the world state that lives outside them. It is the
/// copy in memory, over buffers it reuses; writing it to a file as compressed chunks is a layer above
/// (work/m2-snapshots/questions.md, A1).
/// </summary>
/// <remarks>
/// The parts, in the order a writer of this snapshot writes them: the store directory (where each store's
/// byte form sits and how long it is), the tick, the world seed, the ID table, every store in the world's own
/// store order (each as its written mark, its length and its byte form), then the queued commands in apply
/// order (each as its type, player slot, target tick, sequence and payload bytes). The directory comes first
/// because the ID table behind it carries no total length, so the first store's offset is what tells a reader
/// how far the parts in front of the stores go. The stores come after the table because the table names them,
/// and the queued commands last because they are the only part whose length a tick changes.
/// </remarks>
public sealed partial class WorldSnapshot : ISavedWorldState
{
    // What the arrays of queued commands and of payload bytes grow to the first time a snapshot holds any.
    private const int FirstCommands = 16;
    private const int FirstPayloadBytes = 256;

    /// <summary>What a world faulted at the time names as the call it refused, by the call it was.</summary>
    private const string OfCall = nameof(WorldSnapshot) + "." + nameof(Of);
    private const string TakeAgainCall = nameof(WorldSnapshot) + "." + nameof(TakeAgain);

    private readonly World _world;

    // One buffer a store, in the world's store order, kept from snapshot to snapshot: a store's bytes go
    // into the buffer that store filled last time, which after the first snapshot is already its size
    // (work/m2-snapshots/progress.md, T1: each store's WriteBytes into a pooled writer).
    private readonly StoreByteBuffer[] _storeBytes;
    private readonly NamespacedId[] _storeIds;
    private readonly bool[] _written;

    private SnapshotCommand[] _commands = [];
    private byte[] _payloads = [];

    // The database whose defs Ids names, so the table is built again only when a reload replaced it.
    private DefDatabase _named;

    private WorldSnapshot(World world)
    {
        _world = world;
        _storeBytes = new StoreByteBuffer[world.StoreCount];
        _storeIds = new NamespacedId[world.StoreCount];
        _written = new bool[world.StoreCount];
        for (var at = 0; at < _storeBytes.Length; at++)
        {
            // The IDs are the snapshot's own: which stores a world has is fixed at its build, and a
            // snapshot answers for the stores it holds and not for the world it was taken from.
            _storeBytes[at] = new StoreByteBuffer();
            _storeIds[at] = world.GetStore(at).Id;
        }

        _named = world.Defs;
        Ids = TableOf(_named);
    }

    /// <summary>
    /// The table that maps the dense integers this snapshot's bytes use back to <c>pack:name</c> (design
    /// sections 4.3 and 6). Its store section numbers the world's stores, in the world's own store order,
    /// which is fixed at the world's build; its content section names the defs of the database the world
    /// held when the snapshot was last taken, and a world handed no content has no content section.
    /// </summary>
    public IdTable Ids { get; private set; }

    /// <summary>The number of the tick the saved world would have run next.</summary>
    public long Tick { get; private set; }

    /// <summary>The saved world's random root.</summary>
    public WorldSeed Seed { get; private set; }

    /// <summary>How many stores the snapshot holds: every store of the world.</summary>
    public int StoreCount => _storeBytes.Length;

    /// <summary>How many commands the snapshot holds: those queued for ticks the saved world had not run.</summary>
    public int QueuedCommandCount { get; private set; }

    /// <summary>
    /// Takes a snapshot of <paramref name="world"/> as it stands. The world must be between two ticks with
    /// nothing of a tick half done, which is where an autosave takes its copy.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="Economicon.Sim.WorldFaultedException">
    /// A tick of the world failed: its stores hold half of a tick that did not happen, and a save of that is
    /// one a host would restore from and never know was broken.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A tick of the world is running, or a sim event or an entity command is waiting: a snapshot checks
    /// both rather than keeping them, and names the one that is not empty.
    /// </exception>
    public static WorldSnapshot Of(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var snapshot = new WorldSnapshot(world);
        snapshot.Take(OfCall);
        return snapshot;
    }

    /// <summary>
    /// Restores <paramref name="world"/> from this snapshot: every store's byte form and written mark, the
    /// tick, and the commands queued for ticks the saved world had not run. The world must be built from the
    /// same modules and inputs and be between two ticks; everything it held is replaced, and it is refused
    /// without changing anything when its stores are not this snapshot's (<see cref="World.Restore(ISavedWorldState)"/>).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="Economicon.Core.ByteFormatException">
    /// The world's stores or its random root are not the snapshot's, naming what differs.
    /// </exception>
    /// <exception cref="InvalidOperationException">A tick of the world is running.</exception>
    public void RestoreInto(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Restore(this);
    }

    IdTableSection? ISavedWorldState.ContentNames =>
        Ids.TryGetSection(IdTable.ContentSection, out var content) ? content : null;

    NamespacedId ISavedWorldState.StoreIdAt(int index) => GetStore(index).Id;

    ReadOnlySpan<byte> ISavedWorldState.StoreBytesAt(int index) => GetStore(index).Bytes;

    bool ISavedWorldState.StoreWrittenMarkAt(int index) => GetStore(index).WrittenSinceItsLastHash;

    /// <summary>
    /// Takes a snapshot of the same world again, into the buffers this snapshot already has: what an
    /// autosave every so many ticks does, so only the first copy of a world ever grows a buffer. Everything
    /// the snapshot held before is replaced.
    /// </summary>
    /// <exception cref="InvalidOperationException">As <see cref="Of"/>.</exception>
    public void TakeAgain() => Take(TakeAgainCall);

    /// <summary>
    /// The snapshot's <paramref name="index"/>th store, in the world's own store order, which is the order
    /// its <see cref="Ids"/> store section numbers and the order the hash trail lists.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="StoreCount"/>.
    /// </exception>
    public SnapshotStore GetStore(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _storeBytes.Length);
        return new SnapshotStore(_storeIds[index], _storeBytes[index].Written, _written[index]);
    }

    /// <summary>
    /// The queued command that applies <paramref name="index"/>th: by target tick, then player slot, then
    /// sequence, as the saved world's queue held them. Its payload is over the snapshot's own bytes, good
    /// until the snapshot is taken again.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="QueuedCommandCount"/>.
    /// </exception>
    public Command GetQueuedCommand(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, QueuedCommandCount);
        ref readonly var queued = ref _commands[index];
        return new Command(
            queued.Type,
            queued.PlayerSlot,
            queued.TargetTick,
            queued.Sequence,
            _payloads.AsSpan(queued.PayloadOffset, queued.PayloadLength));
    }

    // The call is named by the caller: Of and TakeAgain copy the world the same way, and a host refused one
    // of them wants to read which it asked for off the fault. Both names are constants because a save of a
    // healthy world allocates nothing (BackgroundSaveAllocationTests).
    private void Take(string refusedCall)
    {
        _world.ThrowIfFaulted(refusedCall);
        RefuseAWorldThatIsNotAtATickBoundary(_world);
        NameTheContent();
        Tick = _world.Tick;
        Seed = _world.Seed;
        for (var at = 0; at < _storeBytes.Length; at++)
        {
            var store = _world.GetStore(at);

            // Before the bytes: writing a store's form does not hash it, so the mark is of the store as it
            // stands, and reading it first keeps that so whatever a store's WriteBytes comes to do.
            _written[at] = store.WrittenSinceItsLastHash;
            _storeBytes[at].Clear();
            store.WriteBytes(_storeBytes[at]);
        }

        TakeTheQueuedCommands();
    }

    // A reload replaces the world's database rather than changing it (WorldContent.Apply), so the table is
    // built again only when the world holds another one: a save of a healthy world allocates nothing
    // (BackgroundSaveAllocationTests).
    private void NameTheContent()
    {
        if (ReferenceEquals(_world.Defs, _named))
        {
            return;
        }

        _named = _world.Defs;
        Ids = TableOf(_named);
    }

    // The stores of the snapshot and the defs of a database, in one table: a dense integer in the bytes
    // means nothing without it (moddability rule, "Stable, namespaced identity"). A world handed no content
    // gets no content section, because a builder makes no section nothing was added to.
    private IdTable TableOf(DefDatabase defs)
    {
        var ids = new IdTableBuilder();
        for (var at = 0; at < _storeIds.Length; at++)
        {
            ids.Add(IdTable.StoreSection, at, _storeIds[at]);
        }

        defs.FillContentSection(ids);
        return ids.Build();
    }

    // The world's queue copied in apply order, payloads and all: the queue's own bytes are good only until
    // the next submit or tick, and a snapshot outlives both.
    private void TakeTheQueuedCommands()
    {
        var count = _world.QueuedCommandCount;
        if (_commands.Length < count)
        {
            Array.Resize(ref _commands, int.Max(count, int.Max(FirstCommands, checked(_commands.Length * 2))));
        }

        var payloadBytes = 0;
        for (var at = 0; at < count; at++)
        {
            payloadBytes += _world.GetQueuedCommand(at).Payload.Length;
        }

        if (_payloads.Length < payloadBytes)
        {
            Array.Resize(
                ref _payloads, int.Max(payloadBytes, int.Max(FirstPayloadBytes, checked(_payloads.Length * 2))));
        }

        var offset = 0;
        for (var at = 0; at < count; at++)
        {
            var command = _world.GetQueuedCommand(at);
            command.Payload.CopyTo(_payloads.AsSpan(offset));
            _commands[at] = new SnapshotCommand
            {
                TargetTick = command.TargetTick,
                Sequence = command.Sequence,
                PlayerSlot = command.PlayerSlot,
                PayloadOffset = offset,
                PayloadLength = command.Payload.Length,
                Type = command.Type,
            };

            offset += command.Payload.Length;
        }

        QueuedCommandCount = count;
    }

    // What the snapshot checks instead of keeping it (design sections 4.4 and 4.7): the sim event queue and
    // the entity command buffer are empty at every tick boundary, so a snapshot of a world where either
    // holds something is a snapshot of a world mid-tick. Those two come before the running-tick check, so a
    // system that asks for one is told what of the tick is half done and not only that its tick is running;
    // each message names the running system as well, so neither reason hides the other.
    private static void RefuseAWorldThatIsNotAtATickBoundary(World world)
    {
        if (!world.EventQueueIsEmpty)
        {
            throw new InvalidOperationException(
                "A snapshot of a world cannot be taken while a sim event is waiting to be read: the sim event "
                + "queue is empty at every tick boundary, so a snapshot checks it rather than keeping it. "
                + RunningNow(world));
        }

        if (!world.EntityCommandBufferIsEmpty)
        {
            throw new InvalidOperationException(
                "A snapshot of a world cannot be taken while a spawn or a removal is waiting to be applied: "
                + "the entity command buffer is empty at every tick boundary, so a snapshot checks it rather "
                + "than keeping it. " + RunningNow(world));
        }

        if (world.RunningSystem != default)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"System '{world.RunningSystem}' asked for a snapshot of its world while tick {world.Tick} runs: a snapshot is taken between two ticks, where no tick has half happened."));
        }
    }

    private static string RunningNow(World world) =>
        world.RunningSystem == default
            ? "No system of the world is running."
            : FormattableString.Invariant($"System '{world.RunningSystem}' is running tick {world.Tick}.");
}
