// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>
/// What the test modules' sim event carries: a row of a ledger and the amount posted to it. A payload is
/// not world state, so nothing is asked of its layout beyond holding no reference.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct Signal(long Row, long Amount);
