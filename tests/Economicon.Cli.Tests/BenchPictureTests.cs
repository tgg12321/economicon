// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// `econ bench &lt;suite&gt; --pictures &lt;folder&gt;`: every scenario of the pass that has a picture to save
/// writes it into that folder, under its own name, and both reports say where it went. Measured on
/// <see cref="TestBench"/>, whose scenarios save a picture of their own rather than a drawn frame: what a
/// rendering scene saves is proved where the scene is (Economicon.Cli.Rendering.Tests).
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchPictureTests
{
    // Design section 9: 0 ok, 3 an engine error.
    private const int EngineError = 3;

    private const string FileName = "baselines.jsonl";

    /// <summary>The scenario of the pass below, and the name of the picture econ chooses for it.</summary>
    private const string One = "test:one";

    private const string ItsPicture = "test-one.png";

    [Test]
    public void Bench_WithPicturesAndAScenarioThatSavesOne_WritesItUnderTheScenariosName_AndSaysSoInBothReports()
    {
        using var baselines = BaselinesFolder.Create();
        using var pictures = PicturesFolder.Create();
        var path = baselines.FilePath(FileName);
        RecordABaselineIn(path);

        var asJson = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path, "--pictures", pictures.Path],
            OneScenarioThatSavesAPicture);
        var asText = TestBench.Run(
            ["bench", "test", "--baselines", path, "--pictures", pictures.Path],
            OneScenarioThatSavesAPicture);

        using var report = JsonDocument.Parse(asJson.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        var written = pictures.Under(ItsPicture);
        Assert.Multiple(() =>
        {
            Assert.That(asJson.ExitCode, Is.Zero, asJson.Error);
            Assert.That(File.Exists(written), Is.True, $"no picture at '{written}'");

            // The path a reader of econ's JSON is given, which is the path the picture really is at.
            Assert.That(scenario.GetProperty("picture").GetString(), Is.EqualTo(written));
            Assert.That(asText.Output, Does.Contain($"picture {written}"));
        });
    }

    // A folder named under one econ was given, which nothing has been made at yet: the owner points the
    // option at where he wants the pictures, and econ makes it rather than refusing the run.
    [Test]
    public void Bench_WithPicturesInAFolderThatIsNotThereYet_MakesItAndWritesThePictureInIt()
    {
        using var baselines = BaselinesFolder.Create();
        using var pictures = PicturesFolder.Create();
        var path = baselines.FilePath(FileName);
        RecordABaselineIn(path);
        var folder = pictures.Under("not-there-yet");

        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path, "--pictures", folder],
            OneScenarioThatSavesAPicture);

        using var report = JsonDocument.Parse(run.Output);
        var written = Path.Combine(folder, ItsPicture);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(File.Exists(written), Is.True, $"no picture at '{written}'");
            Assert.That(
                report.RootElement.GetProperty("scenarios")[0].GetProperty("picture").GetString(),
                Is.EqualTo(written));
        });
    }

    // A relative folder reaches the report as the one full path every message and the picture itself are at,
    // as the baseline file does (BenchCommand.MeasureOnTheHost).
    [Test]
    public void Bench_WithPicturesInARelativeFolder_SaysWhereThePictureWentInFull()
    {
        using var baselines = BaselinesFolder.Create();
        using var pictures = PicturesFolder.Create();
        var path = baselines.FilePath(FileName);
        RecordABaselineIn(path);
        var relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), pictures.Path);

        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path, "--pictures", relative],
            OneScenarioThatSavesAPicture);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(
                report.RootElement.GetProperty("scenarios")[0].GetProperty("picture").GetString(),
                Is.EqualTo(pictures.Under(ItsPicture)));
        });
    }

    // The field is there and empty for a run that asked for no pictures, as the produced value is for a
    // scenario that says nothing: a reader always finds it, and the text report says nothing.
    [Test]
    public void Bench_WithoutPictures_WritesNoneAndTheReportNamesNone()
    {
        using var baselines = BaselinesFolder.Create();
        using var pictures = PicturesFolder.Create();
        var path = baselines.FilePath(FileName);

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], OneScenarioThatSavesAPicture);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], OneScenarioThatSavesAPicture);

        using var report = JsonDocument.Parse(asJson.Output);
        Assert.Multiple(() =>
        {
            Assert.That(
                report.RootElement.GetProperty("scenarios")[0].GetProperty("picture").ValueKind,
                Is.EqualTo(JsonValueKind.Null));
            Assert.That(asText.Output, Does.Not.Contain("picture"));
            Assert.That(Directory.GetFiles(pictures.Path), Is.Empty);
        });
    }

    // Every scenario of the engine's own suites but the rendering one draws nothing, so a pass of them with
    // --pictures writes nothing and says nothing: the option is for the scenarios that have a frame.
    [Test]
    public void Bench_WithPicturesAndAScenarioThatSavesNone_WritesNothingAndTheReportNamesNone()
    {
        using var baselines = BaselinesFolder.Create();
        using var pictures = PicturesFolder.Create();
        var path = baselines.FilePath(FileName);
        RecordABaselineIn(path);

        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path, "--pictures", pictures.Path],
            static clock => [TestBench.FiftyMicrosecondTicks(clock, One)]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(
                report.RootElement.GetProperty("scenarios")[0].GetProperty("picture").ValueKind,
                Is.EqualTo(JsonValueKind.Null));
            Assert.That(Directory.GetFiles(pictures.Path), Is.Empty);
        });
    }

    // A file where the folder should be cannot become one, and a pass that could not keep its pictures does
    // not spend the measurement first: the folder is made before the first tick, as the baseline file is
    // checked before it.
    [Test]
    public void Bench_WithPicturesAtAPathAFileIsAt_ExitsThree_NamesIt_AndMeasuresNothing()
    {
        using var baselines = BaselinesFolder.Create();
        using var pictures = PicturesFolder.Create();
        var path = baselines.FilePath(FileName);
        var notAFolder = pictures.Under(ItsPicture);
        File.WriteAllText(notAFolder, "not a folder");

        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path, "--pictures", notAFolder],
            OneScenarioThatSavesAPicture);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(run.Output, Is.Empty);
            Assert.That(run.Error, Does.Contain(notAFolder).And.Contain("pictures"));
        });
    }

    // econ chooses where the picture goes and hands the scenario that path; the scenario writes it and
    // answers with the path it wrote, which is what the report carries.
    // The scenario's own times are what every pass below measures, so a baseline it meets is what makes a
    // run that kept its pictures an ordinary clean pass rather than one reported as a missing baseline.
    private static void RecordABaselineIn(string path) =>
        BaselineFile.ReadFrom(path)
            .Record(TestBench.Machine, One, new ScenarioBaseline(50_000, 50_000, 50_000));

    private static BenchmarkScenario[] OneScenarioThatSavesAPicture(FakeClock clock) =>
    [
        new(One, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
            _ => _ => clock.Advance(49))
        {
            SavePicture = WriteOnePixel,
        },
    ];

    // A real picture, written through the engine's own encoder as a rendering scene's is, so what the option
    // leaves behind here is a file a viewer opens.
    private static string WriteOnePixel(string path)
    {
        using var file = File.Create(path);
        new PngEncoder().Write(file, 1, 1, [0x20, 0x40, 0x60]);
        return path;
    }
}
