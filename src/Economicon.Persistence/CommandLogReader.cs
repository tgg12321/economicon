// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Reads a command log back: the command types the run carried, then every command in the order the ticks
/// applied them. What <see cref="CommandLogWriter"/> wrote, this reads.
/// </summary>
/// <remarks>
/// A log is a file, so it is untrusted input however it was made: every number is read with
/// <see cref="ByteReader"/> and judged against the log's own header, and a log that says anything else - the
/// wrong four opening bytes, a version this build does not read, a type the header does not name, a record
/// cut short, bytes where a record should start - is a <see cref="ByteFormatException"/> and never another
/// exception.
/// </remarks>
public ref struct CommandLogReader
{
    private readonly NamespacedId[] _types;

    // The types' keys, sorted, and where the type of each sits in _types: a record names its type by the key
    // NamespacedId gives it, the same number in every process, and this resolves it with nothing allocated.
    private readonly ulong[] _sortedKeys;
    private readonly int[] _typeOfSortedKey;

    // How long the whole log is, so a refusal can say which byte of it the record it refused starts at.
    private readonly int _logByteCount;

    private ByteReader _reader;

    /// <summary>Reads the header of <paramref name="log"/> and stands at its first record.</summary>
    /// <exception cref="ByteFormatException"><paramref name="log"/> is not a command log this build reads.</exception>
    public CommandLogReader(ReadOnlySpan<byte> log)
    {
        _logByteCount = log.Length;
        _reader = new ByteReader(log);
        RefuseWhatIsNotACommandLog(ref _reader);
        Version = _reader.ReadByte("format version");
        if (Version != CommandLogFormat.Version)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The command log is of format version {Version}, and this build reads version "
                    + $"{CommandLogFormat.Version}."),
                CommandLogFormat.Magic.Length,
                "format version");
        }

        CommandPayloadByteLimit = PayloadByteLimitIn(ref _reader);
        _types = TypesIn(ref _reader);
        (_sortedKeys, _typeOfSortedKey) = SortedByKey(_types);
    }

    /// <summary>The version of the layout the log was written in.</summary>
    public int Version { get; }

    /// <summary>The most payload bytes a command of this log carries, as its header says.</summary>
    public int CommandPayloadByteLimit { get; }

    /// <summary>The command types the run carried, in the order its header lists them.</summary>
    public IReadOnlyList<NamespacedId> CommandTypes => _types;

    /// <summary>
    /// The log's next command, or false at its end. The payload is a view of the log's own bytes, to be
    /// copied by a caller that keeps it.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The record does not read, or names a command type the log's header does not.
    /// </exception>
    public bool TryReadNext(out Command command)
    {
        if (_reader.Remaining == 0)
        {
            command = default;
            return false;
        }

        var tick = _reader.ReadInt64("tick");
        var playerSlot = _reader.ReadInt32("player slot");
        var sequence = _reader.ReadInt64("sequence");
        var keyAt = _logByteCount - _reader.Remaining;
        var type = TypeOf(_reader.ReadUInt64("command type"), keyAt);
        var payload = _reader.ReadBlock("payload", CommandPayloadByteLimit);
        command = new Command(type, playerSlot, tick, sequence, payload);
        return true;
    }

    private static void RefuseWhatIsNotACommandLog(ref ByteReader reader)
    {
        var opening = reader.ReadRawBytes("the opening bytes", CommandLogFormat.Magic.Length);
        if (!opening.SequenceEqual(CommandLogFormat.Magic))
        {
            throw new ByteFormatException(
                $"A command log starts with the bytes '{Convert.ToHexString(CommandLogFormat.Magic)}', and "
                + $"this one starts with '{Convert.ToHexString(opening)}'.",
                0,
                "the opening bytes");
        }
    }

    private static int PayloadByteLimitIn(ref ByteReader reader)
    {
        var limit = reader.ReadUInt32("command payload byte limit");
        if (limit is 0 or > ByteLimits.DefaultBlockBytes)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The command log says a command of it carries at most {limit} payload bytes, and a "
                    + $"command carries between 1 and {ByteLimits.DefaultBlockBytes} of them."),
                CommandLogFormat.Magic.Length + sizeof(byte),
                "command payload byte limit");
        }

        return (int)limit;
    }

    private static NamespacedId[] TypesIn(ref ByteReader reader)
    {
        // A type takes at least its length and one character of text, and the count is read under the
        // bytes left, so a log cannot ask for an array larger than itself.
        var count = reader.ReadCount("command types", ByteLimits.DefaultCount, sizeof(uint) + 1);
        var types = new NamespacedId[count];
        for (var i = 0; i < count; i++)
        {
            types[i] = reader.ReadNamespacedId("command type");
        }

        return types;
    }

    private static (ulong[] Keys, int[] TypeOfKey) SortedByKey(NamespacedId[] types)
    {
        var keys = new ulong[types.Length];
        var typeOfKey = new int[types.Length];
        for (var i = 0; i < types.Length; i++)
        {
            keys[i] = types[i].Key;
            typeOfKey[i] = i;
        }

        Array.Sort(keys, typeOfKey);
        for (var i = 1; i < keys.Length; i++)
        {
            if (keys[i] == keys[i - 1])
            {
                throw new ByteFormatException(
                    $"The command log names the command type '{types[typeOfKey[i]]}' twice, so a record "
                    + $"could not say which of them it is.",
                    0,
                    "command type");
            }
        }

        return (keys, typeOfKey);
    }

    private readonly NamespacedId TypeOf(ulong key, int at)
    {
        var found = Array.BinarySearch(_sortedKeys, key);
        if (found < 0)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A record names the command type key {key}, which the log's header does not name."),
                at,
                "command type");
        }

        return _types[_typeOfSortedKey[found]];
    }
}
