// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>A test component of two whole numbers.</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct Place(long X, long Y);
