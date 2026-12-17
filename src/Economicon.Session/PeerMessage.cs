// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Session;

/// <summary>
/// What a peer sends: the kind byte that tells a command from a turn on one transport, and the sizes a
/// bounds-checked read needs. The layouts are in work/m2-play-sessions/progress.md (T1):
/// <code>
/// command (a peer -> the ordering peer)   turn (the ordering peer -> every peer)
///   u8     kind = 1                         u8     kind = 2
///   u64    command type key                 i64    tick
///   i32    player slot                      u32    command count, then that many records of
///   i64    target tick                        u64  command type key
///   i64    sequence                           i32  player slot
///   u32    payload length                     i64  sequence
///   bytes  payload                            u32  payload length
///                                             bytes payload
/// </code>
/// A record inside a turn does not repeat the target tick: the turn's own tick is it, so no message can
/// contradict itself. One more kind travels before any of them, from each peer to the ordering peer
/// (work/m2-multi-peer-checks/progress.md, T3):
/// <code>
/// session start (a peer -> the ordering peer)
///   u8     kind = 3
///   u32    module count, then that many records of
///            u32   id length, then that many ASCII bytes
///            i32   major
///            i32   minor
///            i32   patch
/// </code>
/// </summary>
internal static class PeerMessage
{
    internal const byte CommandKind = 1;
    internal const byte TurnKind = 2;
    internal const byte SessionStartKind = 3;

    /// <summary>The bytes a command message takes before its payload.</summary>
    internal const int CommandHeaderBytes =
        sizeof(byte) + sizeof(ulong) + sizeof(int) + sizeof(long) + sizeof(long) + sizeof(uint);

    /// <summary>The bytes a turn message takes before its records.</summary>
    internal const int TurnHeaderBytes = sizeof(byte) + sizeof(long) + sizeof(uint);

    /// <summary>The fewest bytes one record of a turn can take: its header with an empty payload.</summary>
    internal const int SmallestRecordBytes = sizeof(ulong) + sizeof(int) + sizeof(long) + sizeof(uint);

    /// <summary>
    /// The bytes the turn of a pile of <paramref name="commandCapacity"/> commands and
    /// <paramref name="payloadByteCapacity"/> payload bytes takes when every command in that pile targets
    /// one tick, which is the largest turn a session of those capacities can gather. In <see cref="long"/>,
    /// because capacities a host passes in can be any <see cref="int"/> and the sum of them is what is
    /// judged against a transport's limit.
    /// </summary>
    internal static long LargestTurnBytesOfAPileOf(int commandCapacity, int payloadByteCapacity) =>
        TurnHeaderBytes + ((long)commandCapacity * SmallestRecordBytes) + payloadByteCapacity;
}
