// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;
using SampleScreen.Presentation;

namespace Economicon.Quality.Tests;

/// <summary>
/// A pack with no code in it may give the sample screen's chart another series or a chart of its own, and the
/// run draws it (work/m5-sample-screen/goal.md, T15). The room the draw list keeps for lines, for their points
/// and for the labels around them comes from the screen that was opened, not from the one chart and the two
/// series the base layout writes, so each of these packs draws its lines and writes its picture. What the list
/// still cannot hold leaves the sample's own message and a nonzero code behind, never a stack trace.
/// </summary>
/// <remarks>
/// Slow, not fast: each case loads packs, makes a device and draws to a tick far enough in that every series
/// has a history (.claude/rules/tests.md). Each run is given a folder of packs of its own, built as the one
/// beside the program is built: the base pack, the engine's navigation keys and a mod pack over them with one
/// more def file in it.
/// </remarks>
[Category("Slow")]
public class SampleScreenModChartTests
{
    private const int Held = 0;

    // What the defs below write where the mod pack's own ID goes. The packs the sample's data mod is made of
    // are named by nothing but their own files and their own tests (SamplePackNamesTests), so this file asks
    // the sample where its mod pack sits and what it is called rather than writing either down.
    private const string TheMod = "THEMOD";

    private const int Width = 1920;
    private const int Height = 1080;

    /// <summary>
    /// Far enough in that every series of every chart has a point for each tick behind it, so a series that
    /// was not drawn shows as lines that are missing rather than as a chart nobody could tell apart.
    /// </summary>
    private const int RunTick = 120;

    /// <summary>
    /// How many line segments one series holds at <see cref="RunTick"/>: a point a published tick, the first
    /// of them starting no segment. The plot at this picture's size is wider than the points it holds, so no
    /// two of them are reduced into one and the count is the same on every machine.
    /// </summary>
    private const int SegmentsASeriesHolds = RunTick;

    /// <summary>A device, a pack and a few hundred frames; two minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    // SampleScreen.Run.dll is beside these tests because the project references the sample, so it is the one
    // the solution build produced in this configuration, with its packs beside it.
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScreen.Run.dll");

    private static readonly string PacksBesideTheProgram = Path.Combine(AppContext.BaseDirectory, "samples");

    /// <summary>A third series on the chart the base pack declares, patched in by ID as any mod patches one.</summary>
    private const string AThirdSeries = """
        [
          {
            "type": "engine:widget",
            "id": "samplescreen:spread",
            "patch": {
              "series": [
                { "binding": "Highest", "colour": "#50a0c8" },
                { "binding": "Lowest", "colour": "#c88050" },
                { "binding": "Highest", "colour": "#a0c850" }
              ]
            }
          }
        ]
        """;

    /// <summary>
    /// A second chart of the mod's own beside the first, with the table narrowed to leave it room: a chart
    /// pushed off the edge of the screen draws nothing, and a case about drawing has to draw.
    /// </summary>
    private const string ASecondChart = """
        [
          {
            "type": "engine:widget",
            "id": "samplescreen:entries",
            "patch": { "width": { "pixels": 600 } }
          },
          {
            "type": "engine:widget",
            "id": "THEMOD:second-spread",
            "screen": "samplescreen:main",
            "kind": "engine:line-chart",
            "holder": "samplescreen:lines-tab",
            "pointsHeld": { "points": 256 },
            "width": { "pixels": 440 },
            "height": { "pixels": 896 },
            "series": [
              { "binding": "Highest", "colour": "#50a0c8" },
              { "binding": "Lowest", "colour": "#c88050" }
            ]
          }
        ]
        """;

    /// <summary>
    /// A table whose rows are shorter than the sample's own row height, which is how many rows it counted the
    /// screen could hold: nothing about charts, and the one shortage a pack can still reach.
    /// </summary>
    private const string ShorterTableRows = """
        [
          {
            "type": "engine:widget",
            "id": "samplescreen:entries",
            "patch": { "rowHeight": { "pixels": 8 } }
          }
        ]
        """;

    [TestCase(
        SampleScreenModChartTests.AThirdSeries,
        3,
        TestName = "SampleScreenRun_OverAPackThatGivesTheChartAThirdSeries_DrawsEveryLineAndWritesItsPicture")]
    [TestCase(
        SampleScreenModChartTests.ASecondChart,
        4,
        TestName = "SampleScreenRun_OverAPackThatDeclaresASecondChart_DrawsEveryLineAndWritesItsPicture")]
    public async Task SampleScreenRun_OverAPackThatAddsChartLines_DrawsEveryLineAndWritesItsPicture(
        string defs, int series)
    {
        using var folder = ScratchFolder.Create();
        var picture = folder.PathOf("screen.png");

        var run = await RunAsync(folder, defs, picture);

        Assert.That(run.ExitCode, Is.EqualTo(Held), run.Output);
        using var report = JsonDocument.Parse(run.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(
                report.RootElement.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Does.Contain(SampleScreenPacks.ModPackId),
                "the pack under test was not loaded, so the run drew the base screen");
            Assert.That(
                SegmentsOf(report),
                Is.EqualTo(series * SegmentsASeriesHolds),
                "the frame drew fewer lines than the packs declare series");
            Assert.That(new FileInfo(picture).Length, Is.GreaterThan(0), "the run wrote no picture");
        });
    }

    /// <summary>
    /// And the boundary: a pack that draws more of something than the run counted on is told what fell short
    /// and by how much, with no picture and a nonzero code. A stack trace says nothing about the pack
    /// (work/m5-sample-screen/goal.md, T1).
    /// </summary>
    [Test]
    public async Task SampleScreenRun_OverAPackTheDrawListCannotHold_NamesTheShortageAndWritesNoPicture()
    {
        using var folder = ScratchFolder.Create();
        var picture = folder.PathOf("screen.png");

        var run = await RunAsync(folder, ShorterTableRows, picture);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero, run.Output);
            Assert.That(
                run.StandardError,
                Does.Contain("could not draw the packs it loaded").And.Contain("draw list"),
                "the run did not name the shortage as the sample's own failure");
            Assert.That(
                run.StandardError,
                Does.Not.Contain("   at "),
                "the run left a stack trace where whoever wrote the pack reads its message");
            Assert.That(File.Exists(picture), Is.False, "a run that could not draw the screen wrote a picture");
            Assert.That(run.StandardOutput, Is.Empty, "a run that could not draw the screen reported a frame");
        });
    }

    // One run of the sample over a folder of packs built as the one beside the program is: the engine's
    // navigation keys, the base pack and the mod pack that depends on it, with one more def file of the mod's
    // in it. The font comes with the copy, because a mod pack's font is a file of the pack and not a name.
    private static Task<CommandResult> RunAsync(ScratchFolder folder, string defs, string picture)
    {
        var content = folder.PathOf("samples");
        Copy(PacksBesideTheProgram, content);
        File.WriteAllText(
            Path.Combine(SampleScreenPacks.ModPackIn(content), "defs", "chart.json"),
            "// SPDX-License-Identifier: AGPL-3.0-only" + Environment.NewLine
                + defs.Replace(TheMod, SampleScreenPacks.ModPackId, StringComparison.Ordinal));
        return Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Sample,
                "--capture", picture,
                "--variant", "modded",
                "--content", content,
                "--tick", RunTick.ToString(CultureInfo.InvariantCulture),
                "--size", FormattableString.Invariant($"{Width}x{Height}"),
            ]);
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var folder in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, folder)));
        }

        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)));
        }
    }

    private static int SegmentsOf(JsonDocument report) =>
        report.RootElement.GetProperty("host").GetProperty("render")
            .GetProperty("lineSegmentsDrawn").GetInt32();
}
