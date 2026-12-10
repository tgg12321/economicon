// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The record the <c>serialize-load</c> scenario writes and reads: the size and shape of a command (design
/// section 4.7: command type, player, target tick, sequence, payload), 52 bytes in the byte format. It is not
/// the engine's command, which a later goal declares; the build writes its writer and reader, as it does for
/// any struct a mod marks. The order of the members here is the order of its bytes.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public partial record struct SerializeLoadRecord(
    int CommandType, int Player, long TargetTick, int Sequence, SerializeLoadPayload Payload);
