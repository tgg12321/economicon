// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Mercator.Testing;
using NUnit.Framework;

namespace Mercator.Cli.Rendering.Tests;

/// <summary>
/// The lit planet scene in the shape a game runs it in: another thread writes the next full set of records
/// while the planet turns, and the thread that draws only hands the set over and submits the frame
/// (<see cref="Mercator.Render.CellRecords.ReplaceOffTheFrame"/>). At a frequency the fast tier can afford;
/// the measured scene is the same shape with 400,002 cells (<see cref="PlanetLoadTestsFullSize"/>).
/// </summary>
[NonParallelizable]
public class PlanetLoadOffTheFrameTests
{
    // The same 642-cell planet the on-the-frame fixture reads (PlanetLoadTests).
    private const int Frequency = 8;

    // Frames the zone capture is read over: the first of them hands a set over, because the set the scene was
    // raised with has arrived by then and the preparing thread has the next one ready.
    private const int FramesCaptured = 4;

    private PlanetLoad _load = null!;

    [OneTimeSetUp]
    public void RaiseThePlanet() => _load = new PlanetLoad(Frequency, preparedOffTheFrame: true);

    [OneTimeTearDown]
    public void TakeThePlanetDown() => _load.Dispose();

    // Handing a set over off the frame is what the scene exists to measure, and the thread that writes the
    // records is the scene's own: a byte allocated on either of them is a hitch the measurement must see.
    [Test]
    public void TurningThePlanetAndHandingItsRecordsOverOffTheFrameAllocatesNothing()
    {
        var frames = _load.FramesRun;
        var replacements = _load.Replacements;
        var offTheFrame = _load.BytesAllocatedOffTheFrame;

        var bytes = Allocation.Measure(5, 20, _ => _load.RunTick());

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(_load.FramesRun - frames, Is.EqualTo(25), "frames the measurement ran");
            Assert.That(
                _load.BytesAllocatedOffTheFrame - offTheFrame,
                Is.Zero,
                "bytes the upload thread, the packing threads and the thread writing the records allocated");
            Assert.That(
                _load.Replacements, Is.GreaterThan(replacements), "full sets of records the measured frames handed over");
        });
    }

    // What the whole goal is for: the thread that draws does no work that grows with the number of cells. It
    // neither writes a record - the scene's own thread does that - nor checks or packs one, and the id of the
    // thread that packed says where the packing really ran (goal.md, *Done when*).
    [Test]
    public void Frame_OfAPlanetPreparedOffTheFrame_ChecksAndPacksNoRecordOnTheThreadThatDraws()
    {
        this.RunFramesUntilSetsHaveBeenHandedOver(2);

        using var frameJson = JsonDocument.Parse(_load.LastFrameJson);
        var report = frameJson.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(
                _load.Produced,
                Does.Contain("0 records checked on the thread that draws"),
                "records of the last set the thread that draws checked and packed itself");
            Assert.That(report.GetProperty("cellRecordsCheckedOnTheFrameThread").GetInt32(), Is.Zero);
            Assert.That(
                report.GetProperty("cellRecordsPackedOnThread").GetInt32(),
                Is.Not.EqualTo(report.GetProperty("frameThread").GetInt32()),
                "the thread that packed the records against the thread that drew");
            Assert.That(report.GetProperty("cellRecordHandOversRefused").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("cellsInRecordSets").GetInt32(), Is.EqualTo(_load.Cells));
        });
    }

    // The on-the-frame shape's captured frame holds both per-cell stretches - the caller's fill and the
    // engine's pack (PlanetLoadTests). This shape's holds neither: a frame only hands the set over, so a
    // capture that still named a fill would mean the scene never moved the work off the frame at all.
    [Test]
    public void CapturedFrame_OfThePlanetPreparedOffTheFrame_HoldsNoPerCellWorkOnTheFrame()
    {
        var tick = _load.FrameTick(TimeProvider.System);
        var pass = _load.Frames!;
        pass.CaptureHitchesOver(TimeSpan.Zero);
        var times = new long[FramesCaptured];

        for (var frame = 0; frame < FramesCaptured; frame++)
        {
            tick(frame);
            pass.Collect(times, frame + 1, final: false);
        }

        pass.Collect(times, FramesCaptured, final: true);

        var hitch = pass.Hitches!.Report().Frames[0];
        Assert.That(
            string.Join(", ", hitch.CpuZones.Select(zone => $"{zone.Name}@{zone.Depth}")),
            Is.EqualTo("frame@0, planet:hand-over@1"));
    }

    // Runs frames until the frame that hands the given number of sets over has been submitted, so the report
    // read is that frame's: the one a shape still doing the work on the frame would report its per-cell work
    // in. The second hand-over and not the first, because the set the scene was raised with was packed on the
    // thread that built it, which is the thread the fast tier draws on.
    private void RunFramesUntilSetsHaveBeenHandedOver(long sets)
    {
        var wanted = _load.Replacements + sets;
        while (_load.Replacements < wanted)
        {
            _load.RunTick();
        }
    }
}
