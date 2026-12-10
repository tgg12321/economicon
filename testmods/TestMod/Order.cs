// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace TestMod;

/// <summary>
/// One order on the stand-in mod's workbench: the widgets it asks for and the tick it was placed on. Two
/// whole numbers in declared order with no padding between them, which is what a world's entities may carry
/// (Economicon.Sim, <c>Component</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct Order(long Widgets, long PlacedOnTick);
