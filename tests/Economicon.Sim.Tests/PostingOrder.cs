// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>A posting command as a test writes it down: where it applies in the order, and what it posts.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct PostingOrder(long Tick, int Slot, long Sequence, int Row, long Amount);
