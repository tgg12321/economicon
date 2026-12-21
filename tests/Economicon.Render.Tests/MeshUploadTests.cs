// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Economicon.Render.Tests;

[NonParallelizable]
public class MeshUploadTests
{
    [Test]
    public void Prepare_InvalidAttributesAndTriangles_IdentifiesOffendingValues()
    {
        Vector3[] points = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY];
        Vector2[] uv = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        uint[] triangle = [0, 1, 2];
        Vector3[] bad = [new(float.NaN, 0, 0), default, default];

        Assert.Multiple(() =>
        {
            Reject([], [], [], triangle, "0");
            Reject([.. points, default], points, uv, triangle, "4");
            Reject(points, [], uv, triangle, "normals");
            Reject(points, points, [], triangle, "uvs");
            Reject(points, points, uv, [], "0");
            Reject(points, points, uv, [0, 1], "2");
            Reject(points, points, uv, [.. triangle, .. triangle], "6");
            Reject(points, points, uv, [0, 1, 3], "3");
            Reject(bad, points, uv, triangle, "NaN");
            Reject(points, bad, uv, triangle, "NaN");
            Reject(points, points, [default, default, new(0, float.PositiveInfinity)], triangle, "finite");
        });
    }

    private static void Reject(Vector3[] positions, Vector3[] normals, Vector2[] uv, uint[] indices, string detail) =>
        Assert.That(() => MeshGeometry.Prepare(3, 3, positions, normals, uv, indices),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains(detail));
}
