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
internal sealed partial class HexPlanet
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
}
