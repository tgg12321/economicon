// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>A test component of fields of two widths with no gap between them.</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct Load(long Tons, int Crates, int Hold);
