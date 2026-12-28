// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Mercator.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class LitMeshTests
{
    private static Rgba White => new(255, 255, 255, 255);

    private static Rgba Ambient => new(64, 64, 64, 255);

    [TestCase(0f, 0f, 0f, TestName = "ADirectionOfNoLength")]
    [TestCase(float.NaN, 0f, -1f, TestName = "ADirectionThatIsNotANumber")]
    [TestCase(0f, float.PositiveInfinity, -1f, TestName = "ADirectionWithoutEnd")]
    public void SceneLight_WithSuchADirectionToTheSun_SaysWhichPartIsAtFault(float x, float y, float z)
    {
        var light = new SceneLight(new Vector3(x, y, z), White, Ambient);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(() => light.ThrowIfItCannotLightAScene("light"));

        Assert.That(fault!.Message, Does.Contain("towards the sun"));
    }

    [Test]
    public void SceneLight_WithADirectionOfAnyLength_IsAcceptedAndPointsTheSameWay()
    {
        var light = new SceneLight(new Vector3(0, 0, -7), White, Ambient);

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => light.ThrowIfItCannotLightAScene("light"));
            Assert.That(light.UnitToTheSun, Is.EqualTo(new Vector3(0, 0, -1)));
        });
    }
}
