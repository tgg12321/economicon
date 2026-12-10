// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// A store's rows read as a grid: <paramref name="Width"/> cells across and <paramref name="Height"/> cells
/// down, row-major, so the cell at (x, y) is the store's row <c>y * Width + x</c> and row 0 of the grid is
/// its top row. It is registration data and not state: a store's byte form and its hash are the same with a
/// shape and without one.
/// </summary>
/// <param name="Width">The cells across, at least 1.</param>
/// <param name="Height">The cells down, at least 1.</param>
/// <remarks>
/// A shape is checked against the store it is given to, not here, because what makes it wrong is the store:
/// its cells have to be exactly the store's rows, and an error about that names the store
/// (<see cref="TableStore(Economicon.Core.NamespacedId, int, GridShape, System.ReadOnlySpan{System.Type})"/>).
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct GridShape(int Width, int Height);
