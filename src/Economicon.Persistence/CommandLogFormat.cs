// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The bytes of a command log: the four bytes that say what the file is, the version of its layout, and the
/// bytes a record takes. The layout, and why it is this one, are in work/m2-play-sessions/progress.md (T5):
/// <code>
/// header, once
///   bytes  "ECMD", the four bytes a command log starts with
///   u8     format version
///   u32    the most payload bytes a command of this run carried
///   u32    how many command types the run carried, then that many
///     u32 + bytes  the type as pack:name
/// then one record a command, in the order the ticks applied them, to the end of the file
///   i64    tick
///   i32    player slot
///   i64    sequence
///   u64    command type key
///   u32 + bytes  payload
/// </code>
/// A tick with no commands writes nothing: a record carries its own tick, so the log says what every tick
/// applied without a frame for the ticks that applied nothing. The end of the log is the end of its last
/// record; a record cut short is a <see cref="Economicon.Core.ByteFormatException"/>, never an end.
/// </summary>
internal static class CommandLogFormat
{
    /// <summary>The version of the layout this build writes and reads.</summary>
    internal const byte Version = 1;

    /// <summary>The bytes one record takes before its payload, the payload's own length among them.</summary>
    internal const int RecordHeaderBytes =
        sizeof(long) + sizeof(int) + sizeof(long) + sizeof(ulong) + sizeof(uint);

    /// <summary>What the first four bytes of a command log are.</summary>
    internal static ReadOnlySpan<byte> Magic => "ECMD"u8;
}
