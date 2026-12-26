// SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another;
// the run also counts what its frames allocate, which is exact only with no fixture beside it. It shares one
// App: creating a GPU device was seen to take seconds on a loaded PC, and the fixture's set-up does not count
// towards a fast test's 1 s.
[NonParallelizable]
public class SmokeRunTests
{
    private const int Width = 160;
    private const int Height = 90;

    private App _app;
    private QuadReport _quad;

    // The quad's run is made once, here: it creates a pipeline and draws a loop of frames, which on a build
    // server's software GPU, beside the clear's loop, is too near a fast test's 1 s to repeat per test.
    [OneTimeSetUp]
    public void CreateAppAndRunTheQuad()
    {
        _app = new App();
        _quad = SmokeRun.QuadOn(_app, Width, Height);
    }

    [OneTimeTearDown]
    public void DisposeApp() => _app.Dispose();

    [Test]
    public void On_ASmallTarget_ReportsTheSdlTheBackendTheDeviceAndTheSize()
    {
        var report = JsonNode.Parse(SmokeRun.On(_app, Width, Height, clearsPerFrame: 1).ToJson())!;
        TestContext.Out.WriteLine(report.ToJsonString());

        Assert.Multiple(() =>
        {
            Assert.That(report["sdlVersion"]!.GetValue<string>(), Is.EqualTo(App.SdlVersion));
            Assert.That(report["gpuBackend"]!.GetValue<string>(), Is.EqualTo(_app.GpuBackend));
            Assert.That(report["gpuDevice"]!.GetValue<string>(), Is.EqualTo(_app.GpuDevice));
            Assert.That(report["targetWidth"]!.GetValue<int>(), Is.EqualTo(Width));
            Assert.That(report["targetHeight"]!.GetValue<int>(), Is.EqualTo(Height));
            Assert.That(report["error"], Is.Null);
        });
    }

    [Test]
    public void On_ASmallTarget_ReportsEveryPixelOfEachCheckRightAndNoBytesAllocatedPerFrame()
    {
        var run = SmokeRun.On(_app, Width, Height, clearsPerFrame: 1);

        var report = JsonNode.Parse(run.ToJson())!;
        var checks = report["pixelChecks"]!.AsArray();
        Assert.Multiple(() =>
        {
            // Two clears to different colours, the last frame of the loop, the mesh instances and the line.
            Assert.That(checks, Has.Count.EqualTo(5));
            Assert.That(checks.Select(check => check!["name"]!.GetValue<string>()), Is.Unique);
            Assert.That(checks.Select(check => check!["pixels"]!.GetValue<int>()), Is.All.EqualTo(Width * Height));
            Assert.That(checks.Select(check => check!["wrongPixels"]!.GetValue<int>()), Is.All.Zero);
            Assert.That(checks.Select(check => check!["passed"]!.GetValue<bool>()), Is.All.True);
            Assert.That(report["warmUpFrames"]!.GetValue<int>(), Is.Positive);
            Assert.That(report["measuredFrames"]!.GetValue<int>(), Is.Positive);
            Assert.That(report["allocatedBytesPerFrame"]!.GetValue<double>(), Is.Zero);
            Assert.That(Program.ExitCodeFor(run), Is.Zero);
        });
    }

    [Test]
    public void On_ASmallTarget_ReportsTheFenceWaitMethodAndBothTimesOfEveryMeasuredFrame()
    {
        var report = JsonNode.Parse(SmokeRun.On(_app, Width, Height, clearsPerFrame: 1).ToJson())!;

        var timing = report["frameTiming"]!;
        var measuredFrames = report["measuredFrames"]!.GetValue<int>();
        Assert.Multiple(() =>
        {
            Assert.That(timing["method"]!.GetValue<string>(), Is.EqualTo("fence-wait"));
            Assert.That(timing["clearsPerFrame"]!.GetValue<int>(), Is.EqualTo(1));
            Assert.That(MillisecondsOf(timing["submitMilliseconds"]!), Has.Length.EqualTo(measuredFrames).And.All.Positive);
            Assert.That(MillisecondsOf(timing["frameMilliseconds"]!), Has.Length.EqualTo(measuredFrames).And.All.Positive);
        });
    }

    // The one judgement of a time that holds on any machine: a frame starts after the GPU finished the one
    // before it, so the time between the two finishes covers this frame's whole submit.
    [Test]
    public void On_ASmallTarget_ReportsNoFrameShorterThanItsOwnSubmitTime()
    {
        var timing = JsonNode.Parse(SmokeRun.On(_app, Width, Height, clearsPerFrame: 1).ToJson())!["frameTiming"]!;

        var submits = MillisecondsOf(timing["submitMilliseconds"]!);
        var frames = MillisecondsOf(timing["frameMilliseconds"]!);
        Assert.That(frames.Zip(submits, (frame, submit) => frame - submit), Is.All.Not.Negative);
    }

    // Heavy work for the GPU with no shader: every frame clears the whole target several times.
    [Test]
    public void On_ASmallTarget_WithSeveralClearsPerFrame_ReportsThemAndStillEveryPixelRightAndNoBytesAllocated()
    {
        var run = SmokeRun.On(_app, Width, Height, clearsPerFrame: 5);

        var report = JsonNode.Parse(run.ToJson())!;
        Assert.Multiple(() =>
        {
            Assert.That(report["frameTiming"]!["clearsPerFrame"]!.GetValue<int>(), Is.EqualTo(5));
            Assert.That(report["pixelChecks"]!.AsArray().Select(check => check!["passed"]!.GetValue<bool>()), Is.All.True);
            Assert.That(report["allocatedBytesPerFrame"]!.GetValue<double>(), Is.Zero);
        });
    }

    [Test]
    public void On_WithoutAClearPerFrame_ThrowsArgumentOutOfRange()
    {
        Assert.That(() => SmokeRun.On(_app, Width, Height, clearsPerFrame: 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    // What T5 compares between the NativeAOT binary and the regular build: the pixels themselves, as a
    // checksum of every byte read back.
    [Test]
    public void On_ASmallTarget_ReportsWithEachCheckTheSha256OfThePixelsItReadBack()
    {
        var report = JsonNode.Parse(SmokeRun.On(_app, Width, Height, clearsPerFrame: 1).ToJson())!;

        var checksums = report["pixelChecks"]!.AsArray().Select(check => check!["sha256"]!.GetValue<string>()).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(checksums[0], Is.EqualTo(Sha256OfATargetCleared(32, 64, 128, 255)));
            Assert.That(checksums[1], Is.EqualTo(Sha256OfATargetCleared(200, 100, 50, 25)));
            Assert.That(checksums[3], Is.EqualTo(Sha256OfATargetCleared(56, 124, 212, 255)));
            Assert.That(checksums, Has.Length.EqualTo(5).And.Unique);
        });
    }

    // In a target 160 by 90 the quad is 80 pixels wide, and its upper and lower edges run through the centres
    // of rows 22 and 67, which are not judged: 44 rows of 80 pixels under it, and all but 46 rows of 80 around.
    [Test]
    public void QuadOn_ASmallTarget_ReportsEveryPixelRightUnderAndAroundTheQuadAndNoBytesAllocatedPerFrame()
    {
        Assert.Multiple(() =>
        {
            Assert.That((_quad.TextureWidth, _quad.TextureHeight), Is.EqualTo((4, 2)));
            Assert.That(_quad.PixelChecks.Select(check => check.Pixels), Is.EqualTo([80 * 44, (Width * Height) - (80 * 46)]));
            Assert.That(_quad.PixelChecks.Select(check => check.WrongPixels), Is.All.Zero);
            Assert.That(_quad.PixelChecks.Select(check => check.Name), Is.Unique);
            Assert.That(_quad.AllocatedBytesPerFrame, Is.Zero);
        });
    }

    [Test]
    public void QuadOn_ASmallTarget_ReportsTheFenceWaitMethodAndNoMeasuredFrameShorterThanItsOwnSubmitTime()
    {
        var timing = _quad.FrameTiming;
        var measuredFrames = SmokeRun.On(_app, Width, Height, clearsPerFrame: 1).MeasuredFrames;

        Assert.Multiple(() =>
        {
            Assert.That(timing.Method, Is.EqualTo("fence-wait"));
            Assert.That(timing.ClearsPerFrame, Is.EqualTo(1));
            Assert.That(timing.SubmitMilliseconds, Has.Count.EqualTo(measuredFrames).And.All.Positive);
            Assert.That(timing.FrameMilliseconds, Has.Count.EqualTo(measuredFrames));
            Assert.That(timing.FrameMilliseconds.Zip(timing.SubmitMilliseconds, (frame, submit) => frame - submit), Is.All.Not.Negative);
        });
    }

    private static double[] MillisecondsOf(JsonNode times) =>
        [.. times.AsArray().Select(time => time!.GetValue<double>())];

    private static string Sha256OfATargetCleared(byte red, byte green, byte blue, byte alpha)
    {
        var pixels = new byte[Width * Height * 4];
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            (pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]) = (red, green, blue, alpha);
        }

        return Convert.ToHexStringLower(SHA256.HashData(pixels));
    }
}
