// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's comparison of a sample screen capture with the reference committed for the machine that drew it
/// (<c>.github/sample-screen-comparison.ps1</c>), run the way CI runs it. The comparison is what makes a
/// stored reference mean anything (work/m5-sample-screen/goal.md, T7), so the ways it could go green having
/// compared nothing - a reference nobody committed, a capture that was never written, a reference that
/// cannot be read, another machine's or another case's reference read as this one's - are tested here
/// against pictures made for the purpose rather than left to one CI run to show.
/// </summary>
/// <remarks>
/// Slow, not fast: starting pwsh and a second process costs about a second, which no fast test may spend
/// (.claude/rules/tests.md). The pictures are tiny, so what costs time here is the processes and not the
/// comparing.
/// </remarks>
[Category("Slow")]
public class SampleScreenComparisonTests
{
    private const int Held = 0;
    private const int Refused = 1;

    private const string FullHd = "fullhd";
    private const string QuadHd = "quadhd";
    private const string UltraHd = "ultrahd";
    private const string PlayerScaled = "playerscaled";

    // The word the NativeAOT job marks the published binary's captures with.
    private const string NativeBuild = "aot";

    // Tiny: these tests are about the helper, not about a 4K screen. Four pixels are enough for one of them
    // to differ.
    private const int Width = 2;
    private const int Height = 2;

    /// <summary>Two processes and a pwsh start; a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    // econ.dll is beside these tests because the project references the CLI, so it is the one the solution
    // build produced in this configuration.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private static readonly string Script =
        Path.Combine(Worktree.Root, ".github", "sample-screen-comparison.ps1");

    [TestCase(SampleScreenComparisonTests.FullHd, TestName = "SampleScreenComparison_OfTheFullHdCaseMatchingItsReference_Holds")]
    [TestCase(SampleScreenComparisonTests.QuadHd, TestName = "SampleScreenComparison_OfTheQuadHdCaseMatchingItsReference_Holds")]
    [TestCase(SampleScreenComparisonTests.UltraHd, TestName = "SampleScreenComparison_OfTheUltraHdCaseMatchingItsReference_Holds")]
    [TestCase(SampleScreenComparisonTests.PlayerScaled, TestName = "SampleScreenComparison_OfThePlayerScaledCaseMatchingItsReference_Holds")]
    public async Task SampleScreenComparison_OfACaseMatchingItsReference_Holds_AndKeepsTheReportBesideTheCapture(
        string sizeCase)
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = SampleScreenCaptureTests.ScreenNamed(sizeCase);
        Picture(places.Reference(name), shade: 10);
        Picture(places.Capture(name), shade: 10);

        var held = await CompareAsync(places, sizeCase);

        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        using var report = JsonDocument.Parse(File.ReadAllText(places.Report(name)));
        var comparison = report.RootElement;
        Assert.Multiple(() =>
        {
            // The report names both pictures, the rule they were held to and what was measured, so a
            // download says what was compared without the log beside it.
            Assert.That(comparison.GetProperty("reference").GetString(), Does.Contain($"{name}.png"));
            Assert.That(comparison.GetProperty("actual").GetString(), Does.Contain($"{name}.png"));

            // The scene sample's own rule and tolerance, neither widened nor raised for this screen.
            Assert.That(comparison.GetProperty("metric").GetString(), Is.EqualTo("exact-pixels"));
            Assert.That(comparison.GetProperty("tolerancePerChannel").GetInt32(), Is.Zero);
            Assert.That(comparison.GetProperty("pixelsDiffering").GetInt32(), Is.Zero);
            Assert.That(comparison.GetProperty("verdict").GetString(), Is.EqualTo("Same"));

            // Nothing to draw: a difference picture beside a passing capture would be read as a failure.
            Assert.That(File.Exists(places.Difference(name)), Is.False, "a difference picture was drawn");

            // The log carries the measurement too, which is where a comparison is read first.
            Assert.That(held.StandardOutput, Does.Contain(name));
            Assert.That(held.StandardOutput, Does.Contain("exact-pixels"));
        });
    }

    [Test]
    public async Task SampleScreenComparison_WhenTheCaptureDiffersFromItsReference_ExitsRed_AndDrawsTheDifference()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = SampleScreenCaptureTests.ScreenNamed(FullHd);
        Picture(places.Reference(name), shade: 10);
        Picture(places.Capture(name), shade: 10, oddPixel: 200);

        var refused = await CompareAsync(places, FullHd);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("1 of 4 pixels differ"));
            Assert.That(new FileInfo(places.Difference(name)).Length, Is.GreaterThan(0));
        });

        using var report = JsonDocument.Parse(File.ReadAllText(places.Report(name)));
        Assert.Multiple(() =>
        {
            Assert.That(report.RootElement.GetProperty("verdict").GetString(), Is.EqualTo("PixelsDiffer"));
            Assert.That(
                report.RootElement.GetProperty("differencePicture").GetString(),
                Does.Contain($"{name}.difference.png"));
        });
    }

    // A reference nobody committed must be a failure and not a pass over nothing: an empty references folder
    // would otherwise make every machine's check green while no picture was ever held to anything.
    [Test]
    public async Task SampleScreenComparison_WhenNoReferenceIsCommitted_ExitsRed_AndNamesTheOneItLookedFor()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = SampleScreenCaptureTests.ScreenNamed(FullHd);
        Picture(places.Capture(name), shade: 10);

        var refused = await CompareAsync(places, FullHd);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain($"{name}.png"));
            Assert.That(refused.Output, Does.Contain("not there"));
        });
    }

    [Test]
    public async Task SampleScreenComparison_WhenNothingWasCaptured_ExitsRed_AndNamesThePictureItLookedFor()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = SampleScreenCaptureTests.ScreenNamed(UltraHd);
        Picture(places.Reference(name), shade: 10);

        var refused = await CompareAsync(places, UltraHd);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain($"{name}.png"));
            Assert.That(refused.Output, Does.Contain("not there"));
        });
    }

    [Test]
    public async Task SampleScreenComparison_WhenTheReferenceCannotBeRead_ExitsRed_AndNamesIt()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = SampleScreenCaptureTests.ScreenNamed(FullHd);
        File.WriteAllText(places.Reference(name), "this is not a picture");
        Picture(places.Capture(name), shade: 10);

        var refused = await CompareAsync(places, FullHd);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("could not be read"));
        });
    }

    // The reference of the machine that drew the capture, and of no other: a comparison that fell back to
    // another system's picture would be green on a backend nobody has ever looked at the output of, which
    // the goal rules out outright. No argument this script takes can name a machine.
    [Test]
    public async Task SampleScreenComparison_ReadsTheReferenceOfTheMachineThatDrewTheCapture_AndNoOther()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = SampleScreenCaptureTests.ScreenNamed(FullHd);
        Picture(places.Reference(name), shade: 10, oddPixel: 200);
        Picture(places.Reference("screen-someone-elses-fullhd"), shade: 10);
        Picture(places.Capture(name), shade: 10);

        var refused = await CompareAsync(places, FullHd);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(name));
            Assert.That(refused.Output, Does.Not.Contain("someone-elses"));
        });
    }

    // And the reference of the case that was captured: the full-HD and the player-scaled cases are the same
    // number of pixels, so a comparison that reached for the wrong one would be the right size and silently
    // hold a reflowed screen to an unscaled picture.
    [Test]
    public async Task SampleScreenComparison_ReadsTheReferenceOfTheCaseItWasAskedFor_AndNoOther()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var scaled = SampleScreenCaptureTests.ScreenNamed(PlayerScaled);
        Picture(places.Reference(SampleScreenCaptureTests.ScreenNamed(FullHd)), shade: 10);
        Picture(places.Reference(scaled), shade: 10, oddPixel: 200);
        Picture(places.Capture(scaled), shade: 10);

        var refused = await CompareAsync(places, PlayerScaled);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(scaled));
        });
    }

    // CI reads the references and never writes them: a comparison that wrote its render over the reference it
    // disagreed with would make every run green and the stored picture meaningless.
    [Test]
    public async Task SampleScreenComparison_WhenTheCaptureDiffers_LeavesTheReferenceItself_Untouched()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = SampleScreenCaptureTests.ScreenNamed(FullHd);
        Picture(places.Reference(name), shade: 10);
        Picture(places.Capture(name), shade: 10, oddPixel: 200);
        var before = WhatTheReferencesHold(places);

        var refused = await CompareAsync(places, FullHd);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(WhatTheReferencesHold(places), Is.EqualTo(before));
        });
    }

    // The bug this catches: a difference picture an earlier comparison left behind, uploaded beside a capture
    // that matches, which reads as a failure of a run that had none.
    [Test]
    public async Task SampleScreenComparison_WhenAnEarlierDifferencePictureIsStillThere_LeavesNoneBehindOnAPass()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = SampleScreenCaptureTests.ScreenNamed(FullHd);
        Picture(places.Reference(name), shade: 10);
        Picture(places.Capture(name), shade: 10);
        File.WriteAllText(places.Difference(name), "a difference picture an earlier comparison left behind");

        var held = await CompareAsync(places, FullHd);

        Assert.Multiple(() =>
        {
            Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
            Assert.That(File.Exists(places.Difference(name)), Is.False, "the earlier difference was kept");
        });
    }

    // A capture of a named build is held to the machine's own reference, which carries no build: there is one
    // picture per machine and case, and a build of its own would mean the published binary was held to a
    // picture nobody has looked at.
    [Test]
    public async Task SampleScreenComparison_OfANamedBuild_HoldsItToTheReferenceOfTheMachine_NotOfTheBuild()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        var name = $"screen-{ThisMachine.Trail}-{NativeBuild}-{FullHd}";
        Picture(places.Reference(SampleScreenCaptureTests.ScreenNamed(FullHd)), shade: 10);
        Picture(places.Capture(name), shade: 10);

        var held = await CompareAsync(places, FullHd, NativeBuild);

        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        using var report = JsonDocument.Parse(File.ReadAllText(places.Report(name)));
        var comparison = report.RootElement;
        Assert.Multiple(() =>
        {
            // The report and the difference picture are named after the capture, so the build's own upload
            // carries them and neither build's comparison can overwrite the other's.
            Assert.That(comparison.GetProperty("actual").GetString(), Does.Contain($"{name}.png"));
            Assert.That(
                comparison.GetProperty("reference").GetString(),
                Does.Contain($"{SampleScreenCaptureTests.ScreenNamed(FullHd)}.png"));
            Assert.That(comparison.GetProperty("verdict").GetString(), Is.EqualTo("Same"));
        });
    }

    private static Task<CommandResult> CompareAsync(Places places, string sizeCase, string build = "") =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Script,
                "-Econ", "dotnet",
                "-Assembly", Econ,
                "-Case", sizeCase,
                "-Captures", places.Captures,
                "-References", places.References,
                .. build.Length > 0 ? new[] { "-Build", build } : [],
            ]);

    /// <summary>A picture of one flat shade, with one pixel of another where a difference is wanted.</summary>
    private static void Picture(string path, byte shade, byte? oddPixel = null)
    {
        var pixels = new byte[Width * Height * 4];
        Array.Fill(pixels, shade);
        if (oddPixel is { } other)
        {
            Array.Fill(pixels, other, 0, 4);
        }

        using var file = File.Create(path);
        new PngEncoder().WriteRgba(file, Width, Height, pixels);
    }

    /// <summary>Every reference's name and bytes, so a run that touched one of them shows up.</summary>
    private static string WhatTheReferencesHold(Places places) =>
        string.Join(
            '\n',
            Directory
                .EnumerateFiles(places.References)
                .Order(StringComparer.Ordinal)
                .Select(path => $"{Path.GetFileName(path)} {Convert.ToHexString(File.ReadAllBytes(path))}"));

    /// <summary>The two folders one comparison reads and writes: the committed references and the captures.</summary>
    private sealed record Places(string References, string Captures)
    {
        public static Places In(ScratchFolder folder)
        {
            var places = new Places(folder.PathOf("references"), folder.PathOf("captures"));
            Directory.CreateDirectory(places.References);
            Directory.CreateDirectory(places.Captures);
            return places;
        }

        public string Reference(string name) => Path.Combine(References, $"{name}.png");

        public string Capture(string name) => Path.Combine(Captures, $"{name}.png");

        public string Report(string name) => Path.Combine(Captures, $"{name}.comparison.json");

        public string Difference(string name) => Path.Combine(Captures, $"{name}.difference.png");
    }
}
