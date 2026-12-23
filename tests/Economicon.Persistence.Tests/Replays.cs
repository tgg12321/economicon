// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What the replay tests share: the bytes of a recorded run, built without a world so a fuzz case costs
/// nothing but the writer, the replays those cases start from, and where a replay's own fields sit so a test
/// can change one and see it refused.
/// </summary>
/// <remarks>
/// The offsets are written out by hand rather than taken from the writer, so a change to the documented
/// layout fails a test rather than hiding behind it.
/// </remarks>
internal static class Replays
{
    /// <summary>Which byte of a replay says what version of the layout it is written in.</summary>
    internal const int VersionAt = 4;

    /// <summary>
    /// Which bytes say what simulation version recorded the replay: the four right after the layout version,
    /// which is where a refusal reads them from.
    /// </summary>
    internal const int SimulationVersionAt = VersionAt + sizeof(byte);

    /// <summary>What a chunk spends on its kind and its length before its own bytes.</summary>
    internal const int ChunkHeaderBytes = sizeof(byte) + sizeof(uint);

    /// <summary>How many numbers after the seed a replay records a world's inputs as.</summary>
    private const int WorldInputCount = 10;

    /// <summary>The most payload bytes a command of these replays carries.</summary>
    private const int PayloadByteLimit = 1024;

    /// <summary>The command types these replays carry.</summary>
    private static readonly NamespacedId[] CommandTypes = [new("play:post")];

    /// <summary>The modules these replays were recorded on.</summary>
    private static readonly ReplayModule[] Modules =
    [
        new(new NamespacedId("play:trade"), new ModuleVersion(1, 0, 0)),
        new(new NamespacedId("play:money"), new ModuleVersion(2, 3, 4)),
    ];

    /// <summary>The payload of every command these replays record.</summary>
    private static readonly byte[] Payload = [1, 2, 3, 4];

    /// <summary>The hash over the defs of the content a packed replay was recorded over.</summary>
    internal const ulong ContentHashRecorded = 0x0123_4567_89AB_CDEF;

    /// <summary>The packs a replay of <see cref="Shapes"/> records, where it records any.</summary>
    internal static readonly FingerprintedPack[] PacksRecorded =
    [
        new("sample", new PackVersion(1, 0, 0)),
        new("weather", new PackVersion(2, 3, 4)),
    ];

    /// <summary>
    /// The content a packed replay was recorded over: the packs above and a hash over their defs. The
    /// module list of a fingerprint is not written to a replay - the head's own list is the one a playback
    /// reads - so it is left empty here.
    /// </summary>
    internal static readonly ContentFingerprint ContentRecorded =
        ContentFingerprint.Of(PacksRecorded, [], [], ContentHashRecorded);

    /// <summary>The code the packs of a recording brought, as the head names it where there is any.</summary>
    internal static readonly FingerprintedCode[] CodeRecorded =
    [
        new(PacksRecorded[0].Id, "code/Sample.dll", 0x1122_3344_5566_7788),
        new(PacksRecorded[1].Id, "code/Weather.dll", 0x99AA_BBCC_DDEE_FF00),
    ];

    /// <summary>
    /// The content a recording over code mods was made over: the packs above with the assemblies they
    /// brought, which is the part a replay of the newest version carries and one of the version before does
    /// not.
    /// </summary>
    internal static readonly ContentFingerprint ContentRecordedWithCode =
        ContentFingerprint.Of(PacksRecorded, [], CodeRecorded, ContentHashRecorded);

    /// <summary>
    /// A replay recorded over packs, which the shapes before it are not: the pack list and the content hash
    /// are bytes anyone may have written, so a fuzz case and a refusal test both need a replay that has
    /// them.
    /// </summary>
    internal static readonly byte[] PackedShape = BytesOf(commands: 1, checkpoints: 1, ContentRecorded);

    /// <summary>
    /// A replay recorded over packs that brought code, which carries the code part the shapes before it have
    /// no bytes of at all.
    /// </summary>
    internal static readonly byte[] CodedShape = BytesOf(commands: 1, checkpoints: 1, ContentRecordedWithCode);

    /// <summary>
    /// The replays a fuzz case starts from: one with nothing recorded, one of a single tick, runs long
    /// enough to hold several checkpoints among their commands, one recorded over packs and one over packs
    /// that brought code.
    /// </summary>
    internal static readonly byte[][] Shapes =
    [
        BytesOf(commands: 0, checkpoints: 0),
        BytesOf(commands: 0, checkpoints: 1),
        BytesOf(commands: 1, checkpoints: 0),
        BytesOf(commands: 1, checkpoints: 1),
        BytesOf(commands: 4, checkpoints: 2),
        BytesOf(commands: 8, checkpoints: 4),
        PackedShape,
        CodedShape,
    ];

    /// <summary>How many modules a replay of <see cref="Shapes"/> names.</summary>
    internal static int ModuleCount => Modules.Length;

    /// <summary>What a world of these replays was built from, as a run records it.</summary>
    internal static ReplayWorldInputs Inputs =>
        new()
        {
            Seed = new WorldSeed(7),
            ChunkSize = 64,
            MaximumLiveEntityIds = 1024,
            StartingEntityRows = 16,
            StartingEntityCommands = 16,
            CheckpointInterval = 2,
            CommandCapacity = 64,
            CommandPayloadByteCapacity = 4096,
            CommandPayloadByteLimit = PayloadByteLimit,
            EventCapacity = 64,
            DefCount = 0,
        };

    /// <summary>
    /// The bytes of a replay carrying <paramref name="commands"/> commands and
    /// <paramref name="checkpoints"/> checkpoints, recorded over <paramref name="content"/>, closed: what a
    /// run leaves in a file.
    /// </summary>
    internal static byte[] BytesOf(int commands, int checkpoints, ContentFingerprint? content = null)
    {
        using var into = new MemoryStream();
        using (var writer =
            new ReplayWriter(into, Inputs, Modules, CommandTypes, commandLogCopy: null, start: null, content))
        {
            for (var checkpoint = 0; checkpoint < checkpoints; checkpoint++)
            {
                writer.Checkpoint(checkpoint * Inputs.CheckpointInterval, (ulong)checkpoint + 1);
            }

            for (var command = 0; command < commands; command++)
            {
                writer.CommandLog.Record(
                    new Command(CommandTypes[0], playerSlot: 0, command + 1, command, Payload));
            }
        }

        return into.ToArray();
    }

    /// <summary>Reads <paramref name="bytes"/> back as a replay under <paramref name="limits"/>.</summary>
    internal static Replay ReadFrom(byte[] bytes, ReplayReadLimits? limits = null)
    {
        using var read = new MemoryStream(bytes);
        return Replay.ReadFrom(read, limits ?? new ReplayReadLimits());
    }

    /// <summary>
    /// Where the length of the replay's first chunk sits. That chunk is the command log's header, whose own
    /// bytes open with the log's four opening bytes - the only place a replay holds them - and a chunk's
    /// length is the four bytes in front of them.
    /// </summary>
    internal static int FirstChunkLengthAt(byte[] replay) => replay.AsSpan().IndexOf("ECMD"u8) - sizeof(uint);

    /// <summary>
    /// Writes <paramref name="version"/> as the simulation version the replay was recorded by, which is how
    /// a test makes a replay of another engine version: the writer only ever writes this build's own.
    /// </summary>
    internal static void SetSimulationVersion(byte[] replay, int version) =>
        BinaryPrimitives.WriteUInt32LittleEndian(replay.AsSpan(SimulationVersionAt), (uint)version);

    /// <summary>Writes <paramref name="length"/> as the length of the replay's first chunk.</summary>
    internal static void SetFirstChunkLength(byte[] replay, uint length) =>
        BinaryPrimitives.WriteUInt32LittleEndian(replay.AsSpan(FirstChunkLengthAt(replay)), length);

    /// <summary>
    /// Where <paramref name="which"/> sits in <paramref name="replay"/>. The world inputs are the last of
    /// the head, so they end where the first chunk's kind byte begins, and the nine numbers follow the seed.
    /// </summary>
    internal static int WorldInputAt(byte[] replay, WorldInput which) =>
        FirstChunkLengthAt(replay) - sizeof(byte) - (WorldInputCount * sizeof(int))
        + ((int)which * sizeof(int));

    /// <summary>
    /// Writes <paramref name="value"/> over <paramref name="which"/> of the world a replay records, which is
    /// how a test makes a file a reader accepts and a playback cannot build a world from.
    /// </summary>
    internal static void SetWorldInput(byte[] replay, WorldInput which, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(replay.AsSpan(WorldInputAt(replay, which)), value);

    /// <summary>
    /// Where the hash over the content's defs sits: the eight bytes before the seed, which is itself the
    /// eight bytes before the first world input.
    /// </summary>
    internal static int ContentHashAt(byte[] replay) =>
        WorldInputAt(replay, WorldInput.ChunkSize) - sizeof(ulong) - sizeof(ulong);

    /// <summary>
    /// Where <see cref="CodedShape"/> says how many assemblies its packs brought: the code part ends at the
    /// content hash, and the count stands in front of the files <see cref="CodeRecorded"/> holds. Only a
    /// replay that carries code has these bytes at all.
    /// </summary>
    internal static int CodeCountAt(byte[] replay)
    {
        var listed = 0;
        foreach (var assembly in CodeRecorded)
        {
            listed += (2 * sizeof(uint)) + assembly.PackId.Length + assembly.Path.Length + sizeof(ulong);
        }

        return ContentHashAt(replay) - listed - sizeof(uint);
    }

    /// <summary>
    /// Where the replay says how many packs it was recorded over: the pack list ends at the content hash of
    /// a replay with no code, and the count stands in front of the packs <see cref="PacksRecorded"/> holds.
    /// </summary>
    internal static int PackCountAt(byte[] replay)
    {
        var listed = 0;
        foreach (var pack in PacksRecorded)
        {
            listed += sizeof(uint) + pack.Id.Length + (3 * sizeof(int));
        }

        return ContentHashAt(replay) - listed - sizeof(uint);
    }

    /// <summary>Where the first pack's ID sits: its length, right after the count.</summary>
    internal static int FirstPackIdAt(byte[] replay) => PackCountAt(replay) + sizeof(uint);

    /// <summary>Where the first pack's major version sits: right after its ID.</summary>
    internal static int FirstPackVersionAt(byte[] replay) =>
        FirstPackIdAt(replay) + sizeof(uint) + PacksRecorded[0].Id.Length;

    /// <summary>Writes <paramref name="count"/> as how many packs the replay was recorded over.</summary>
    internal static void SetPackCount(byte[] replay, uint count) =>
        BinaryPrimitives.WriteUInt32LittleEndian(replay.AsSpan(PackCountAt(replay)), count);
}
