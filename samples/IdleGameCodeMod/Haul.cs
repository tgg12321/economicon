// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace IdleGameCodeMod;

/// <summary>
/// What one order to the salvage yard says: how much scrap to take out of the heap. Marked the way a pack
/// marks its own payloads, so the build writes its reader and writer (<see cref="ByteFormatAttribute"/>) and
/// a host, a script or another mod can send the order without this assembly.
/// </summary>
/// <param name="Units">
/// How much scrap to take. The heap has to hold at least this much for the order to be taken, and nothing is
/// taken by an order for none or less.
/// </param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct Haul(long Units);
