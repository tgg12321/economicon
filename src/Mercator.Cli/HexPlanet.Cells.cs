// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Mercator.Cli;

/// <summary>
/// The cells of the hex planet: the ring of lattice triangles around each of them, the cap cut from that
/// ring, and the stitching that closes the surface between the caps. The lattice itself is in
/// <c>HexPlanet.cs</c>.
/// </summary>
internal sealed partial class HexPlanet
{
    // The triangles around each cell, in the order they ring it, packed one cell after another. A cell's ring
    // is walked rather than sorted: from one triangle, the next is the one sharing the side the cell is
    // entered along, which rings the cell counter-clockwise seen from outside the planet - the way the fan
    // cut from the ring is then wound (Cut).
    private static (int[] Ring, int[] Starts) TrianglesAroundEveryCell(int[] triangles)
    {
        var cells = 0;
        foreach (var point in triangles)
        {
            cells = Math.Max(cells, point + 1);
        }

        var starts = new int[cells + 1];
        foreach (var point in triangles)
        {
            starts[point + 1]++;
        }

        for (var cell = 0; cell < cells; cell++)
        {
            starts[cell + 1] += starts[cell];
        }

        var filling = new int[cells];
        var ring = new int[triangles.Length];
        for (var triangle = 0; triangle * 3 < triangles.Length; triangle++)
        {
            for (var corner = 0; corner < 3; corner++)
            {
                var point = triangles[(triangle * 3) + corner];
                ring[starts[point] + filling[point]++] = triangle;
            }
        }

        for (var cell = 0; cell < cells; cell++)
        {
            Walk(triangles, ring.AsSpan(starts[cell], starts[cell + 1] - starts[cell]), cell);
        }

        return (ring, starts);
    }

    // Puts a cell's triangles in ring order in place. Each step looks for the triangle that holds the cell and
    // the corner this one leaves along; a surface with a hole or a cell whose triangles do not close would
    // leave one unfound, which is a fault in the subdivision above rather than something a caller can cause.
    private static void Walk(int[] triangles, Span<int> around, int cell)
    {
        for (var step = 0; step < around.Length - 1; step++)
        {
            var shared = Entered(triangles, around[step], cell);
            var found = false;
            for (var later = step + 1; later < around.Length && !found; later++)
            {
                if (Holds(triangles, around[later], shared))
                {
                    (around[step + 1], around[later]) = (around[later], around[step + 1]);
                    found = true;
                }
            }

            if (!found)
            {
                throw new InvalidOperationException(
                    $"The triangles around cell {cell} do not close a ring; the subdivision is wrong.");
            }
        }
    }

    // The corner a triangle's winding reaches just before the cell's own, which the next triangle round the
    // ring also holds. Walking against each triangle's own winding is what turns the ring the other way.
    private static int Entered(int[] triangles, int triangle, int cell)
    {
        for (var corner = 0; corner < 3; corner++)
        {
            if (triangles[(triangle * 3) + corner] == cell)
            {
                return triangles[(triangle * 3) + ((corner + 2) % 3)];
            }
        }

        throw new InvalidOperationException($"Triangle {triangle} does not hold cell {cell}.");
    }

    private static bool Holds(int[] triangles, int triangle, int point) =>
        triangles[triangle * 3] == point
        || triangles[(triangle * 3) + 1] == point
        || triangles[(triangle * 3) + 2] == point;

    // Cuts every cell as its own fan: a vertex for each triangle around it, at that triangle's middle on the
    // unit sphere. Every vertex carries the cell's number and the cell's own direction as its normal, so the
    // whole cap rises and shades as one.
    private (Vector3[] Positions, Vector3[] Normals, uint[] Cells) Cut(
        int[] triangles, (int[] Ring, int[] Starts) around)
    {
        var vertices = around.Ring.Length;
        var positions = new Vector3[vertices];
        var normals = new Vector3[vertices];
        var cells = new uint[vertices];
        for (var cell = 0; cell < this.Cells; cell++)
        {
            for (var slot = around.Starts[cell]; slot < around.Starts[cell + 1]; slot++)
            {
                var triangle = around.Ring[slot];
                positions[slot] = Vector3.Normalize(
                    this.CellCentres[triangles[triangle * 3]]
                    + this.CellCentres[triangles[(triangle * 3) + 1]]
                    + this.CellCentres[triangles[(triangle * 3) + 2]]);
                normals[slot] = this.CellCentres[cell];
                cells[slot] = (uint)cell;
            }
        }

        return (positions, normals, cells);
    }

    // Every cell's fan first, then the stitching that closes the surface between the caps: a wall along each
    // side two cells share and a triangle at each corner three of them meet. The stitching needs no vertex of
    // its own, because a corner where three cells meet is already three vertices, one of each cell, at the
    // same place; a cell's height then moves its caps and its share of the stitching together, and no slit
    // can open between two cells at different heights.
    private static uint[] CutAndStitch(
        int[] triangles, (int[] Ring, int[] Starts) around, int capIndices, int cells)
    {
        var latticeTriangles = triangles.Length / 3;

        // Three sides to a lattice triangle and two triangles to a side, so half as many sides again as
        // triangles; each side takes a wall of two triangles and each triangle a corner of one.
        var sides = latticeTriangles * 3 / 2;
        var indices = new uint[capIndices + (sides * 6) + (latticeTriangles * 3)];
        var at = Caps(around, cells, indices);
        at = Walls(triangles, around, indices, at);
        at = CornersOfThreeCells(triangles, around, indices, at);
        if (at != indices.Length)
        {
            throw new InvalidOperationException(
                $"The surface cut {at / 3} triangles, not the {indices.Length / 3} its cells and sides need.");
        }

        return indices;
    }

    private static int Caps((int[] Ring, int[] Starts) around, int cells, uint[] indices)
    {
        var at = 0;
        for (var cell = 0; cell < cells; cell++)
        {
            var from = around.Starts[cell];
            var ringed = around.Starts[cell + 1] - from;
            for (var fan = 1; fan < ringed - 1; fan++)
            {
                indices[at++] = (uint)from;
                indices[at++] = (uint)(from + fan);
                indices[at++] = (uint)(from + fan + 1);
            }
        }

        return at;
    }

    // A wall of two triangles along every side two cells share, walked from the lower-numbered of them so
    // that each side is walled once. A cap walks its own boundary from one corner to the next round the ring,
    // so the wall walks that side back the other way, and the far cap's side the other way again: the whole
    // surface stays wound one way, which is what Edges_OfTheSurface_AreTraversedOnceEachWay reads.
    private static int Walls(int[] triangles, (int[] Ring, int[] Starts) around, uint[] indices, int at)
    {
        for (var cell = 0; cell < around.Starts.Length - 1; cell++)
        {
            var from = around.Starts[cell];
            var ringed = around.Starts[cell + 1] - from;
            for (var step = 0; step < ringed; step++)
            {
                var here = around.Ring[from + step];
                var neighbour = Entered(triangles, here, cell);
                if (neighbour < cell)
                {
                    continue;
                }

                var next = around.Ring[from + ((step + 1) % ringed)];
                var ours = (uint)(from + step);
                var oursNext = (uint)(from + ((step + 1) % ringed));
                var theirs = CornerOf(around, neighbour, here);
                indices[at++] = oursNext;
                indices[at++] = ours;
                indices[at++] = theirs;
                indices[at++] = oursNext;
                indices[at++] = theirs;
                indices[at++] = CornerOf(around, neighbour, next);
            }
        }

        return at;
    }

    // A triangle at every corner three cells meet, joining the three vertices they each hold there. The three
    // walls that meet at such a corner leave exactly this triangle open between them, and it is wound as the
    // lattice triangle it stands on is, which is the way that answers all three of their open sides.
    private static int CornersOfThreeCells(
        int[] triangles, (int[] Ring, int[] Starts) around, uint[] indices, int at)
    {
        for (var triangle = 0; triangle * 3 < triangles.Length; triangle++)
        {
            indices[at++] = CornerOf(around, triangles[triangle * 3], triangle);
            indices[at++] = CornerOf(around, triangles[(triangle * 3) + 1], triangle);
            indices[at++] = CornerOf(around, triangles[(triangle * 3) + 2], triangle);
        }

        return at;
    }

    // The vertex a cell holds at a corner, found in the cell's own ring: a corner where three cells meet is
    // three vertices, one of each cell, at the same place and each at its own cell's height.
    private static uint CornerOf((int[] Ring, int[] Starts) around, int cell, int triangle)
    {
        for (var slot = around.Starts[cell]; slot < around.Starts[cell + 1]; slot++)
        {
            if (around.Ring[slot] == triangle)
            {
                return (uint)slot;
            }
        }

        throw new InvalidOperationException(
            $"Cell {cell} holds no corner at triangle {triangle}; the subdivision is wrong.");
    }
}
