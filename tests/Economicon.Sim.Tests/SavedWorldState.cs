// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A saved world's state a test builds by hand: the state of a world as it stands, which the test then
/// changes a piece of to see what <see cref="World.Restore(ISavedWorldState)"/> refuses. The snapshot in
/// <c>Economicon.Persistence</c> is the real one; this one lets a test hand a world a queue, a tick or a seed
/// no snapshot of a world would hold.
/// </summary>
internal sealed class SavedWorldState : ISavedWorldState
{
    private readonly NamespacedId[] _ids;
    private readonly byte[][] _bytes;
    private readonly bool[] _marks;
    private readonly List<(NamespacedId Type, int Slot, long Tick, long Sequence, byte[] Payload)> _commands = [];

    private IdTableSection? _content;

    private SavedWorldState(NamespacedId[] ids, byte[][] bytes, bool[] marks, long tick, WorldSeed seed)
    {
        _ids = ids;
        _bytes = bytes;
        _marks = marks;
        Tick = tick;
        Seed = seed;
    }

    public long Tick { get; private set; }

    public WorldSeed Seed { get; private set; }

    public int StoreCount => _ids.Length;

    public int QueuedCommandCount => _commands.Count;

    /// <summary>The state of <paramref name="world"/> as it stands, with nothing queued.</summary>
    internal static SavedWorldState Of(World world)
    {
        var ids = new NamespacedId[world.StoreCount];
        var bytes = new byte[world.StoreCount][];
        var marks = new bool[world.StoreCount];
        for (var at = 0; at < ids.Length; at++)
        {
            var store = world.GetStore(at);
            var written = new ArrayBufferWriter<byte>();
            marks[at] = store.WrittenSinceItsLastHash;
            store.WriteBytes(written);
            ids[at] = store.Id;
            bytes[at] = written.WrittenSpan.ToArray();
        }

        return new SavedWorldState(ids, bytes, marks, world.Tick, world.Seed);
    }

    /// <summary>
    /// The whole state of <paramref name="world"/> as it stands, its queue and all: what a real snapshot of
    /// the world holds, for a test that puts a world back where it was and runs it on.
    /// </summary>
    internal static SavedWorldState SnapshotOf(World world)
    {
        var saved = Of(world);
        for (var at = 0; at < world.QueuedCommandCount; at++)
        {
            var queued = world.GetQueuedCommand(at);
            saved._commands.Add(
                (queued.Type, queued.PlayerSlot, queued.TargetTick, queued.Sequence, queued.Payload.ToArray()));
        }

        return saved;
    }

    /// <summary>
    /// What the dense content IDs in these bytes mean: nothing until a test says which database the state
    /// was saved over, as a state built by hand is of no content.
    /// </summary>
    public IdTableSection? ContentNames => _content;

    public NamespacedId StoreIdAt(int index) => _ids[index];

    public ReadOnlySpan<byte> StoreBytesAt(int index) => _bytes[index];

    public bool StoreWrittenMarkAt(int index) => _marks[index];

    public Command GetQueuedCommand(int index)
    {
        var queued = _commands[index];
        return new Command(queued.Type, queued.Slot, queued.Tick, queued.Sequence, queued.Payload);
    }

    /// <summary>The same state with <paramref name="tick"/> as the tick the saved world would run next.</summary>
    internal SavedWorldState At(long tick)
    {
        Tick = tick;
        return this;
    }

    /// <summary>The same state under another random root.</summary>
    internal SavedWorldState WithSeed(ulong seed)
    {
        Seed = new WorldSeed(seed);
        return this;
    }

    /// <summary>
    /// The same state with its stores in the opposite order: a saved state whose writer numbered the stores
    /// otherwise than this build does, which the format allows, since the ID table it carries says which
    /// name each number is.
    /// </summary>
    internal SavedWorldState Reversed()
    {
        Array.Reverse(_ids);
        Array.Reverse(_bytes);
        Array.Reverse(_marks);
        return this;
    }

    /// <summary>
    /// The same state saying its dense content IDs are the ones <paramref name="defs"/> gave, which is what
    /// a snapshot of a world over that database carries.
    /// </summary>
    internal SavedWorldState WithContentOf(DefDatabase defs)
    {
        _content = ContentNamesOf(defs);
        return this;
    }

    /// <summary>The section a save writes for <paramref name="defs"/>: every def's dense ID and its name.</summary>
    internal static IdTableSection ContentNamesOf(DefDatabase defs)
    {
        var ids = new IdTableBuilder();
        defs.FillContentSection(ids);
        ids.Build().TryGetSection(IdTable.ContentSection, out var content);
        return content
            ?? throw new InvalidOperationException("The content loaded for the test names nothing.");
    }

    /// <summary>The same state with the store at <paramref name="index"/> named <paramref name="id"/>.</summary>
    internal SavedWorldState WithStoreNamed(int index, string id)
    {
        _ids[index] = new NamespacedId(id);
        return this;
    }

    /// <summary>
    /// The same state with the bytes of the store named <paramref name="id"/> taken from
    /// <paramref name="other"/>: a state whose stores disagree with each other, which no world writes, since
    /// every store of a world is written at the same moment.
    /// </summary>
    internal SavedWorldState WithTheStoreOf(string id, SavedWorldState other)
    {
        var named = new NamespacedId(id);
        _bytes[Array.IndexOf(_ids, named)] = other._bytes[Array.IndexOf(other._ids, named)];
        return this;
    }

    /// <summary>The same state without the store at <paramref name="index"/>.</summary>
    internal SavedWorldState Without(int index) =>
        new(Dropped(_ids, index), Dropped(_bytes, index), Dropped(_marks, index), Tick, Seed);

    private static T[] Dropped<T>(T[] from, int index) => [.. from[..index], .. from[(index + 1)..]];

    /// <summary>
    /// The same state with one more queued command, kept in the order the calls came in rather than in
    /// apply order, so a test can hand a world a queue no world's own would be in.
    /// </summary>
    internal SavedWorldState WithCommand(string type, int slot, long tick, long sequence, int payloadBytes = 4)
    {
        _commands.Add((new NamespacedId(type), slot, tick, sequence, new byte[payloadBytes]));
        return this;
    }
}
