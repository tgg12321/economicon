// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Mercator.Cli.Rendering.Tests;

/// <summary>
/// The hex planet's geometry, at a frequency small enough for the fast tier. The scene's own frequency makes
/// the same shape with 400,002 cells.
/// </summary>
public class HexPlanetTests
{
    // 10 * 4^2 + 2 = 162 cells: the smallest frequency with hexagons of every kind, three to an icosahedron
    // edge, and still a few thousand vertices.
    private const int Frequency = 4;

    private static readonly HexPlanet Planet = new(Frequency);

    [Test]
    public void Cells_OfTheSurface_AreTenPerSquareOfTheFrequencyAndTwoMore()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Planet.Cells, Is.EqualTo((10 * Frequency * Frequency) + 2));
            Assert.That(Planet.CellCentres, Has.Length.EqualTo(Planet.Cells));
        });
    }

    // Twelve cells of five corners sit where the icosahedron's own corners are and every other cell has six:
    // the planet is a hex surface and the twelve pentagons are what closes it.
    [Test]
    public void Corners_OfTheCells_AreSixEverywhereButTheTwelvePentagons()
    {
        var corners = new int[Planet.Cells];
        foreach (var cell in Planet.CellNumbers)
        {
            corners[cell]++;
        }

        Assert.Multiple(() =>
        {
            Assert.That(corners.Count(c => c == 5), Is.EqualTo(12), "cells of five corners");
            Assert.That(corners.Count(c => c == 6), Is.EqualTo(Planet.Cells - 12), "cells of six corners");
        });
    }

    [Test]
    public void Vertices_OfTheSurface_AllStandOnTheUnitSphere()
    {
        var off = Planet.Positions.Count(p => MathF.Abs(p.Length() - 1f) > 1e-5f);

        Assert.That(off, Is.Zero, "vertices off the unit sphere");
    }

    // A vertex is shaded and raised by the record of the cell it belongs to, so its normal is that cell's own
    // direction and not its corner's: the whole cell rises as one cap and shades as one facet.
    [Test]
    public void Normals_OfACellsVertices_AreAllTheCellsOwnDirection()
    {
        var wrong = 0;
        for (var vertex = 0; vertex < Planet.Positions.Length; vertex++)
        {
            if (Vector3.Distance(Planet.Normals[vertex], Planet.CellCentres[Planet.CellNumbers[vertex]]) > 1e-6f)
            {
                wrong++;
            }
        }

        Assert.That(wrong, Is.Zero, "vertices whose normal is not their cell's direction");
    }

    // Every triangle of a cell's own cap faces away from the planet's centre, which is what the sun lights.
    // The stitching between caps stands along the surface rather than across it, so it is wound against the
    // caps it joins instead (Edges_OfTheSurface_AreTraversedOnceEachWay) and not measured here.
    [Test]
    public void Triangles_OfTheCaps_AllWindOutwards()
    {
        var inwards = 0;
        for (var index = 0; index < Planet.CapIndices; index += 3)
        {
            var a = Planet.Positions[Planet.Triangles[index]];
            var b = Planet.Positions[Planet.Triangles[index + 1]];
            var c = Planet.Positions[Planet.Triangles[index + 2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) <= 0f)
            {
                inwards++;
            }
        }

        Assert.That(inwards, Is.Zero, "triangles winding into the planet");
    }

    // Every triangle of a cell's cap carries that cell's number alone: a cap whose vertices were numbered for
    // two cells would read the wrong record over part of itself. The stitching that follows the caps is the
    // one place a triangle spans cells, on purpose, because that is what makes it follow both their heights.
    [Test]
    public void Triangles_OfTheCaps_EachBelongToOneCell()
    {
        var split = 0;
        for (var index = 0; index < Planet.CapIndices; index += 3)
        {
            var cell = Planet.CellNumbers[Planet.Triangles[index]];
            if (Planet.CellNumbers[Planet.Triangles[index + 1]] != cell
                || Planet.CellNumbers[Planet.Triangles[index + 2]] != cell)
            {
                split++;
            }
        }

        Assert.That(split, Is.Zero, "triangles spanning two cells");
    }

    // The surface is closed and consistently wound: every side of every triangle is walked once one way and
    // once the other by the triangle beside it. A closed surface stays closed however far each cell is raised,
    // which is what keeps the night side and the background from showing between cells of different heights -
    // a cap with an open side would leave one of its edges walked only once.
    [Test]
    public void Edges_OfTheSurface_AreTraversedOnceEachWay()
    {
        var sides = new HashSet<long>();
        var twice = 0;
        for (var index = 0; index < Planet.Triangles.Length; index += 3)
        {
            for (var side = 0; side < 3; side++)
            {
                var from = Planet.Triangles[index + side];
                var to = Planet.Triangles[index + ((side + 1) % 3)];
                if (!sides.Add(((long)from << 32) | to))
                {
                    twice++;
                }
            }
        }

        var unanswered = sides.Count(side => !sides.Contains((side >>> 32) | (side << 32)));
        Assert.Multiple(() =>
        {
            Assert.That(twice, Is.Zero, "sides two triangles walk the same way");
            Assert.That(unanswered, Is.Zero, "sides no triangle walks the other way");
        });
    }

    // The cells tile the sphere: their areas add up to its surface, so none is missing and none is drawn
    // twice. A faceted surface falls a little inside the sphere, which is why this is a close match and not
    // an exact one.
    [Test]
    public void Cells_OfTheSurface_CoverTheWholeSphere()
    {
        var area = 0f;
        for (var index = 0; index < Planet.Triangles.Length; index += 3)
        {
            var a = Planet.Positions[Planet.Triangles[index]];
            var b = Planet.Positions[Planet.Triangles[index + 1]];
            var c = Planet.Positions[Planet.Triangles[index + 2]];
            area += Vector3.Cross(b - a, c - a).Length() / 2f;
        }

        Assert.That(area, Is.EqualTo(4f * float.Pi).Within(5).Percent);
    }

    [Test]
    public void Counts_OfTheSurface_MatchTheArraysItFilled()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Planet.Vertices, Is.EqualTo(60 * Frequency * Frequency));
            Assert.That(Planet.Positions, Has.Length.EqualTo(Planet.Vertices));
            Assert.That(Planet.Normals, Has.Length.EqualTo(Planet.Vertices));
            Assert.That(Planet.Uvs, Has.Length.EqualTo(Planet.Vertices));
            Assert.That(Planet.CellNumbers, Has.Length.EqualTo(Planet.Vertices));
            Assert.That(Planet.Indices, Is.EqualTo(Planet.Triangles.Length));
            Assert.That(Planet.CapIndices, Is.EqualTo(3 * ((40 * Frequency * Frequency) - 4)), "the caps");
            Assert.That(Planet.Indices, Is.EqualTo(3 * ((120 * Frequency * Frequency) - 4)));
            Assert.That(Planet.Triangles.Max(), Is.LessThan((uint)Planet.Vertices));
        });
    }

    // A frequency the surface cannot be built at is refused where it is asked for, not as a wrong shape.
    [TestCase(0)]
    [TestCase(-1)]
    public void HexPlanet_AtAFrequencyBelowOne_IsRefused(int frequency) =>
        Assert.That(() => new HexPlanet(frequency), Throws.InstanceOf<ArgumentOutOfRangeException>());
}
