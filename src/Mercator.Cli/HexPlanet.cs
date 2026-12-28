// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Mercator.Cli;

/// <summary>
/// A hex planet of unit radius: the dual of an icosahedron subdivided <c>frequency</c> times a side, which is
/// 10 f² + 2 cells - hexagons everywhere but the twelve pentagons at the icosahedron's own corners. Each cell
/// is cut as its own fan of triangles carrying its own cell number, so the lit shader reads one record for the
/// whole cell (<c>CellRecords</c>) and neighbouring cells rise to different heights. The caps are then stitched
/// to each other along every shared side and at every corner three of them meet, out of the corners they
/// already hold, so that two cells at different heights are joined by a wall instead of standing apart over a
/// slit. Built once, on the thread that asks; the arrays are the mesh's own and nothing here draws.
/// </summary>
internal sealed class HexPlanet
{
    // The icosahedron this is the dual of: twelve corners on the unit sphere and twenty faces, each wound
    // counter-clockwise seen from outside. The corners are the usual three golden rectangles, normalized.
    private static readonly int[] Faces =
    [
        0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
        1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
        3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
        4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
    ];

    private const int Corners = 12;
    private const int FaceCount = 20;
    private const int EdgeCount = 30;

    /// <summary>Builds the surface at <paramref name="frequency"/> subdivisions of an icosahedron's side.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The frequency is below one.</exception>
    internal HexPlanet(int frequency)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frequency, 1);
        this.Frequency = frequency;
        this.Cells = (10 * frequency * frequency) + 2;
        var corners = IcosahedronCorners();
        var edges = EdgesOfTheFaces();
        this.CellCentres = LatticePoints(frequency, corners, edges);
        var triangles = LatticeTriangles(frequency, edges);
        var around = TrianglesAroundEveryCell(triangles);
        (this.Positions, this.Normals, this.CellNumbers) = Cut(triangles, around);
        this.CapIndices = 3 * (around.Ring.Length - (2 * this.Cells));
        this.Triangles = CutAndStitch(triangles, around, this.CapIndices, this.Cells);
        this.Uvs = new Vector2[this.Positions.Length];
    }

    /// <summary>How many times an icosahedron's side was subdivided.</summary>
    internal int Frequency { get; }

    /// <summary>How many cells the surface holds, which is how many records it reads.</summary>
    internal int Cells { get; }

    /// <summary>Where each cell's middle points, on the unit sphere: the direction the cell faces.</summary>
    internal Vector3[] CellCentres { get; }

    /// <summary>The corners of every cell's fan, on the unit sphere.</summary>
    internal Vector3[] Positions { get; }

    /// <summary>Each vertex's normal, which is its own cell's direction, so a cell shades and rises as one.</summary>
    internal Vector3[] Normals { get; }

    /// <summary>Texel coordinates, all zero: the lit shader reads none, and a mesh takes one a vertex.</summary>
    internal Vector2[] Uvs { get; }

    /// <summary>Which cell each vertex belongs to, which is the record it reads.</summary>
    internal uint[] CellNumbers { get; }

    /// <summary>
    /// The triangles of the surface, three indices each: every cell's fan first, wound outwards, then the
    /// stitching that closes the surface between the caps.
    /// </summary>
    internal uint[] Triangles { get; }

    /// <summary>How many of <see cref="Triangles"/> cut the cells' own caps; the stitching follows them.</summary>
    internal int CapIndices { get; }

    /// <summary>How many vertices the surface holds.</summary>
    internal int Vertices => this.Positions.Length;

    /// <summary>How many triangle indices the surface holds.</summary>
    internal int Indices => this.Triangles.Length;

    private static Vector3[] IcosahedronCorners()
    {
        // The golden ratio, which puts the icosahedron's corners at the corners of three such rectangles.
        var tall = (1f + MathF.Sqrt(5f)) / 2f;
        Vector3[] corners =
        [
            new(-1, tall, 0), new(1, tall, 0), new(-1, -tall, 0), new(1, -tall, 0),
            new(0, -1, tall), new(0, 1, tall), new(0, -1, -tall), new(0, 1, -tall),
            new(tall, 0, -1), new(tall, 0, 1), new(-tall, 0, -1), new(-tall, 0, 1),
        ];
        for (var corner = 0; corner < corners.Length; corner++)
        {
            corners[corner] = Vector3.Normalize(corners[corner]);
        }

        return corners;
    }

    // Which of the thirty edges each face's three sides is, so two faces sharing a side number the lattice
    // points along it the same way and the surface has no seam. An edge is named by its lower corner first.
    private static int[] EdgesOfTheFaces()
    {
        var pairs = new List<(int Low, int High)>(EdgeCount);
        var sides = new int[FaceCount * 3];
        for (var face = 0; face < FaceCount; face++)
        {
            var a = Faces[(face * 3) + 0];
            var b = Faces[(face * 3) + 1];
            var c = Faces[(face * 3) + 2];
            sides[(face * 3) + 0] = Side(pairs, a, b);
            sides[(face * 3) + 1] = Side(pairs, a, c);
            sides[(face * 3) + 2] = Side(pairs, b, c);
        }

        return sides;
    }

    private static int Side(List<(int Low, int High)> pairs, int one, int other)
    {
        var pair = (Math.Min(one, other), Math.Max(one, other));
        var at = pairs.IndexOf(pair);
        if (at < 0)
        {
            at = pairs.Count;
            pairs.Add(pair);
        }

        return at;
    }

    // Every lattice point of every subdivided face, under one global number each, which is the cell it
    // becomes. A point two or three faces share is written by whichever reaches it first and read by the
    // rest, so a shared point is one point and not two a rounding apart.
    private static Vector3[] LatticePoints(int frequency, Vector3[] corners, int[] sides)
    {
        var points = new Vector3[(10 * frequency * frequency) + 2];
        var written = new bool[points.Length];
        for (var face = 0; face < FaceCount; face++)
        {
            var a = corners[Faces[(face * 3) + 0]];
            var ab = corners[Faces[(face * 3) + 1]] - a;
            var ac = corners[Faces[(face * 3) + 2]] - a;
            for (var down = 0; down <= frequency; down++)
            {
                for (var across = 0; across + down <= frequency; across++)
                {
                    var point = LatticePoint(frequency, sides, face, across, down);
                    if (written[point])
                    {
                        continue;
                    }

                    points[point] = Vector3.Normalize(
                        a + (ab * ((float)across / frequency)) + (ac * ((float)down / frequency)));
                    written[point] = true;
                }
            }
        }

        return points;
    }

    // The global number of the lattice point `across` steps towards the face's second corner and `down` steps
    // towards its third: the corner itself, a point on one of the three sides, or a point inside the face.
    // Corners come first, then each side's own points from its lower corner, then each face's inside.
    private static int LatticePoint(int frequency, int[] sides, int face, int across, int down)
    {
        var a = Faces[(face * 3) + 0];
        var b = Faces[(face * 3) + 1];
        var c = Faces[(face * 3) + 2];
        if (across == 0 && down == 0)
        {
            return a;
        }

        if (across == frequency)
        {
            return b;
        }

        if (down == frequency)
        {
            return c;
        }

        if (down == 0)
        {
            return AlongASide(frequency, sides[(face * 3) + 0], a < b ? across : frequency - across);
        }

        if (across == 0)
        {
            return AlongASide(frequency, sides[(face * 3) + 1], a < c ? down : frequency - down);
        }

        if (across + down == frequency)
        {
            return AlongASide(frequency, sides[(face * 3) + 2], b < c ? down : frequency - down);
        }

        // Inside the face, row by row: row `down` holds the points from across 1 to frequency - down - 1, so
        // the rows above this one hold (down - 1)(frequency - 1) less the triangular number of their indices.
        var inside = ((down - 1) * (frequency - 1)) - ((down - 1) * down / 2);
        return Corners
            + (EdgeCount * (frequency - 1))
            + (face * (frequency - 1) * (frequency - 2) / 2)
            + inside
            + across - 1;
    }

    private static int AlongASide(int frequency, int side, int step) =>
        Corners + (side * (frequency - 1)) + step - 1;

    // The small triangles of every subdivided face, as lattice point numbers, wound as their face is: each
    // one becomes a corner shared by the three cells its own corners are.
    private static int[] LatticeTriangles(int frequency, int[] sides)
    {
        var triangles = new int[FaceCount * frequency * frequency * 3];
        var at = 0;
        for (var face = 0; face < FaceCount; face++)
        {
            for (var down = 0; down < frequency; down++)
            {
                for (var across = 0; across + down < frequency; across++)
                {
                    triangles[at++] = LatticePoint(frequency, sides, face, across, down);
                    triangles[at++] = LatticePoint(frequency, sides, face, across + 1, down);
                    triangles[at++] = LatticePoint(frequency, sides, face, across, down + 1);
                    if (across + down + 1 < frequency)
                    {
                        triangles[at++] = LatticePoint(frequency, sides, face, across + 1, down);
                        triangles[at++] = LatticePoint(frequency, sides, face, across + 1, down + 1);
                        triangles[at++] = LatticePoint(frequency, sides, face, across, down + 1);
                    }
                }
            }
        }

        if (at != triangles.Length)
        {
            throw new InvalidOperationException(
                $"A face of {frequency} subdivisions cut {at / 3} triangles, not {triangles.Length / 3}.");
        }

        return triangles;
    }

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
