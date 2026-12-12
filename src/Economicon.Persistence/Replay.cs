// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A recorded run read back (design section 6): what the world was built from, which engine behaviour and
/// which modules recorded it, the command log of every tick and the state hash of every checkpoint tick.
/// What <see cref="ReplayWriter"/> wrote, this reads.
/// </summary>
/// <remarks>
/// A replay is a file, so it is untrusted input however it was made: every number is read with
/// <see cref="ByteReader"/> and a replay that says anything else - the wrong four opening bytes, a version
/// this build does not read, a chunk cut short - is a <see cref="ByteFormatException"/> and never another
/// exception. A chunk of a kind this build does not know is stepped over, so a later build may add one
/// without raising the format version.
/// </remarks>
public sealed class Replay
{
    private readonly byte[] _commandLog;
    private readonly ReplayModule[] _modules;
    private readonly ReplayCheckpoint[] _checkpoints;

    private Replay(
        int version,
        int simulationVersion,
        ReplayModule[] modules,
        ReplayWorldInputs worldInputs,
        byte[] commandLog,
        ReplayCheckpoint[] checkpoints)
    {
        Version = version;
        SimulationVersion = simulationVersion;
        _modules = modules;
        WorldInputs = worldInputs;
        _commandLog = commandLog;
        _checkpoints = checkpoints;
    }

    /// <summary>The version of the layout the replay was written in.</summary>
    public int Version { get; }

    /// <summary>The engine behaviour the run was recorded on; a replay plays back only on that one.</summary>
    public int SimulationVersion { get; }

    /// <summary>The run's modules with their versions, in the order the replay names them.</summary>
    public IReadOnlyList<ReplayModule> Modules => _modules;

    /// <summary>What the run's world was built from.</summary>
    public ReplayWorldInputs WorldInputs { get; }

    /// <summary>
    /// The run's command log, the bytes a run writes to its own <c>commands.ecmd</c>: hand them to
    /// <see cref="CommandLogReader"/> to read the commands back.
    /// </summary>
    public ReadOnlyMemory<byte> CommandLog => _commandLog;

    /// <summary>The tick and state hash of every checkpoint, in the order the run recorded them.</summary>
    public IReadOnlyList<ReplayCheckpoint> Checkpoints => _checkpoints;

    /// <summary>Reads the whole of <paramref name="input"/> as a replay.</summary>
    /// <exception cref="ByteFormatException"><paramref name="input"/> is not a replay this build reads.</exception>
    public static Replay ReadFrom(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var whole = new MemoryStream();
        input.CopyTo(whole);
        return Read(whole.GetBuffer().AsSpan(0, (int)whole.Length));
    }

    private static Replay Read(ReadOnlySpan<byte> replay)
    {
        var reader = new ByteReader(replay);
        RefuseWhatIsNotAReplay(ref reader);
        var version = reader.ReadByte("format version");
        if (version != ReplayFormat.Version)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The replay is of format version {version}, and this build reads version "
                    + $"{ReplayFormat.Version}."),
                ReplayFormat.Magic.Length,
                "format version");
        }

        var simulationVersion = (int)reader.ReadUInt32("simulation version");
        var modules = ModulesIn(ref reader);
        var inputs = InputsIn(ref reader);
        var (commandLog, checkpoints) = ChunksIn(ref reader);
        return new Replay(version, simulationVersion, modules, inputs, commandLog, checkpoints);
    }

    private static void RefuseWhatIsNotAReplay(ref ByteReader reader)
    {
        var opening = reader.ReadRawBytes("the opening bytes", ReplayFormat.Magic.Length);
        if (!opening.SequenceEqual(ReplayFormat.Magic))
        {
            throw new ByteFormatException(
                $"A replay starts with the bytes '{Convert.ToHexString(ReplayFormat.Magic)}', and this one "
                + $"starts with '{Convert.ToHexString(opening)}'.",
                0,
                "the opening bytes");
        }
    }

    private static ReplayModule[] ModulesIn(ref ByteReader reader)
    {
        // A module takes at least its length, one character of text and its three version numbers, and the
        // count is read under the bytes left, so a replay cannot ask for an array larger than itself.
        var count = reader.ReadCount(
            "modules", ByteLimits.DefaultCount, sizeof(uint) + 1 + (3 * sizeof(int)));
        var modules = new ReplayModule[count];
        for (var i = 0; i < count; i++)
        {
            var id = reader.ReadNamespacedId("module");
            var major = reader.ReadInt32("module version major");
            var minor = reader.ReadInt32("module version minor");
            var patch = reader.ReadInt32("module version patch");
            modules[i] = new ReplayModule(id, new ModuleVersion(major, minor, patch));
        }

        return modules;
    }

    private static ReplayWorldInputs InputsIn(ref ByteReader reader) =>
        new()
        {
            Seed = new WorldSeed(reader.ReadUInt64("seed")),
            ChunkSize = reader.ReadInt32("chunk size"),
            MaximumLiveEntityIds = reader.ReadInt32("maximum live entity IDs"),
            StartingEntityRows = reader.ReadInt32("starting entity rows"),
            StartingEntityCommands = reader.ReadInt32("starting entity commands"),
            CheckpointInterval = reader.ReadInt32("checkpoint interval"),
            CommandCapacity = reader.ReadInt32("command capacity"),
            CommandPayloadByteCapacity = reader.ReadInt32("command payload byte capacity"),
            CommandPayloadByteLimit = reader.ReadInt32("command payload byte limit"),
            EventCapacity = reader.ReadInt32("event capacity"),
        };

    private static (byte[] CommandLog, ReplayCheckpoint[] Checkpoints) ChunksIn(ref ByteReader reader)
    {
        var log = new List<byte>();
        var checkpoints = new List<ReplayCheckpoint>();
        while (reader.Remaining > 0)
        {
            var kind = reader.ReadByte("chunk kind");
            var bytes = reader.ReadBlock("chunk", ByteLimits.DefaultBlockBytes);
            switch (kind)
            {
                case ReplayFormat.CommandLogChunk:
                    log.AddRange(bytes);
                    break;
                case ReplayFormat.CheckpointChunk:
                    checkpoints.Add(CheckpointIn(bytes));
                    break;
                default:
                    // A kind a later build added: its length said how far to step, so this replay reads on.
                    break;
            }
        }

        return ([.. log], [.. checkpoints]);
    }

    private static ReplayCheckpoint CheckpointIn(ReadOnlySpan<byte> chunk)
    {
        var reader = new ByteReader(chunk);
        var checkpoint = new ReplayCheckpoint(reader.ReadInt64("checkpoint tick"), reader.ReadUInt64("checkpoint hash"));
        reader.ExpectEnd();
        return checkpoint;
    }
}
