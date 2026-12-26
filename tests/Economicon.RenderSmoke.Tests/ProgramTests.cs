// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

// The program creates an App of its own, and one App may exist in a process at a time, so this fixture never
// runs beside another.
[NonParallelizable]
public class ProgramTests
{
    // Design section 9: 2 usage error, 3 engine error.
    private const int UsageError = 2;
    private const int SdlFailed = 3;

    // Creating a GPU device is slow on a loaded PC (about 0.3 s when quiet, 7 to 17 s seen), against the fast
    // tier's 1 s.
    [Test]
    [Category("Slow")]
    public void Run_OnASmallTarget_ExitsZero_AndWritesTheReportWhosePathItPrints()
    {
        using var folder = new ReportFolder();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["--size", "160x90", "--clears", "3", "--report", folder.Report], output, error);

        var report = JsonNode.Parse(File.ReadAllText(folder.Report))!;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Does.EndWith($"Report: {folder.Report}{output.NewLine}"));
            Assert.That(error.ToString(), Is.Empty);
            Assert.That(report["targetWidth"]!.GetValue<int>(), Is.EqualTo(160));
            Assert.That(report["targetHeight"]!.GetValue<int>(), Is.EqualTo(90));
            Assert.That(report["pixelChecks"]!.AsArray().Select(check => check!["passed"]!.GetValue<bool>()), Is.EqualTo([true, true, true, true, true]));
            Assert.That(report["pixelChecks"]![3]!["name"]!.GetValue<string>(), Is.EqualTo("generated mesh instances"));
            Assert.That(report["pixelChecks"]![4]!["name"]!.GetValue<string>(), Does.StartWith("a flat line of"));
            Assert.That(report["frameTiming"]!["method"]!.GetValue<string>(), Is.EqualTo("fence-wait"));
            Assert.That(report["frameTiming"]!["clearsPerFrame"]!.GetValue<int>(), Is.EqualTo(3));
            Assert.That(report["quad"]!["pixelChecks"]!.AsArray().Select(check => check!["passed"]!.GetValue<bool>()), Is.EqualTo([true, true]));
            Assert.That(report["quad"]!["allocatedBytesPerFrame"]!.GetValue<double>(), Is.Zero);
            Assert.That(report["quad"]!["frameTiming"]!["method"]!.GetValue<string>(), Is.EqualTo("fence-wait"));
            Assert.That(report["quad"]!["frameTiming"]!["frameMilliseconds"]!.AsArray(), Has.Count.EqualTo(report["measuredFrames"]!.GetValue<int>()));
            Assert.That(report["error"], Is.Null);
        });
    }

    // SDL refuses the driver before it creates a device, so this is quick.
    [Test]
    public void Run_WithAGpuDriverSdlDoesNotHave_ExitsThree_AndTheReportAndStandardErrorHoldSdlsError()
    {
        const string SdlsError = "SDL_HINT_GPU_DRIVER no-such-driver unsupported!";
        using var folder = new ReportFolder();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["--gpu-driver", "no-such-driver", "--size", "160x90", "--report", folder.Report], output, error);

        var report = JsonNode.Parse(File.ReadAllText(folder.Report))!;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(SdlFailed));
            Assert.That(error.ToString(), Does.Contain(SdlsError));
            Assert.That(output.ToString(), Does.EndWith($"Report: {folder.Report}{output.NewLine}"));
            Assert.That(report["error"]!.GetValue<string>(), Does.Contain(SdlsError));
            Assert.That(report["sdlVersion"]!.GetValue<string>(), Is.EqualTo(App.SdlVersion));
            Assert.That(report["gpuBackend"], Is.Null);
            Assert.That(report["pixelChecks"]!.AsArray(), Is.Empty);
            Assert.That(report["allocatedBytesPerFrame"], Is.Null);
            Assert.That(report["frameTiming"], Is.Null);
            Assert.That(report["quad"], Is.Null);
        });
    }

    [TestCase("--frobnicate")]
    [TestCase("--size", "big")]
    [TestCase("--size", "160x")]
    [TestCase("--size", "0x90")]
    [TestCase("--size", "160x-90")]
    [TestCase("--clears")]
    [TestCase("--clears", "0")]
    [TestCase("--clears", "many")]
    [TestCase("--report")]
    [TestCase("--gpu-driver")]
    public void Run_WithAnArgumentItCannotUse_ExitsTwo_AndNamesItWithoutRunning(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(args, output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.StartWith("Usage: ").And.Contain(args[^1]));
            Assert.That(output.ToString(), Is.Empty);
        });
    }
}
