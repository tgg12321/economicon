// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Testing;
using NUnit.Framework;

namespace Mercator.Cli.Rendering.Tests;

/// <summary>
/// The lit planet scene at a frequency the fast tier can afford. The measured scene is the same scene with
/// 400,002 cells (<see cref="PlanetLoadTestsFullSize"/>).
/// </summary>
[NonParallelizable]
public class PlanetLoadTests
{
    // 10 * 8^2 + 2 = 642 cells: a planet with every kind of cell and a surface big enough to hold land and
    // sea, built in well under a second.
    private const int Frequency = 8;

    private PlanetLoad _load = null!;

    [OneTimeSetUp]
    public void RaiseThePlanet() => _load = new PlanetLoad(Frequency);

    [OneTimeTearDown]
    public void TakeThePlanetDown() => _load.Dispose();

    // The one thing a frame of this scene does over the mesh field's is arm a full replacement, which packs
    // and validates a record a cell: a frame that allocated there would be a hitch every few frames.
    [Test]
    public void TurningThePlanetAndReplacingItsRecordsAllocatesNothing()
    {
        var frames = _load.FramesRun;
        var replacements = _load.Replacements;
        var onTheUploadThread = _load.UploadBytesAllocated;

        var bytes = Allocation.Measure(5, 20, _ => _load.RunTick());

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(_load.FramesRun - frames, Is.EqualTo(25), "frames the measurement ran");
            Assert.That(
                _load.UploadBytesAllocated - onTheUploadThread, Is.Zero, "bytes the upload thread allocated");
            Assert.That(
                _load.Replacements, Is.GreaterThan(replacements), "full replacements the measured frames armed");
        });
    }

    [Test]
    public void Cells_OfThePlanet_AreTenPerSquareOfTheFrequencyAndTwoMore() =>
        Assert.That(_load.Cells, Is.EqualTo((10 * Frequency * Frequency) + 2));

    // The picture holds a day side and a night side: with one sun and an ambient light, the brightest tenth
    // of the planet's pixels stands well above the darkest tenth, and the darkest are not black either.
    [Test]
    public void Frame_OfThePlanet_HoldsALitSideAndADarkSide()
    {
        _load.RunTick();
        var pixels = new byte[PlanetLoad.SceneWidth * PlanetLoad.SceneHeight * 4];
        _load.ReadThePicture(pixels);

        var brightness = new List<int>(pixels.Length / 4);
        for (var pixel = 0; pixel < pixels.Length; pixel += 4)
        {
            var sum = pixels[pixel] + pixels[pixel + 1] + pixels[pixel + 2];

            // Space is darker than the ambient light leaves any cell, so this keeps the planet alone.
            if (sum > 30)
            {
                brightness.Add(sum);
            }
        }

        brightness.Sort();
        var darkest = brightness[brightness.Count / 10];
        var brightest = brightness[brightness.Count * 9 / 10];
        Assert.Multiple(() =>
        {
            Assert.That(brightness, Has.Count.GreaterThan(100_000), "pixels the planet covers");
            Assert.That(brightest, Is.GreaterThan(3 * darkest), "the lit side against the dark side");
            Assert.That(darkest, Is.GreaterThan(30), "the ambient light on the dark side");
        });
    }
}
