// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Benchmarks;
using Economicon.Platform;
using Economicon.Reports;
using NUnit.Framework;

namespace Economicon.Cli.WithoutSdl.Tests;

/// <summary>
/// What econ loads: the verbs that do not render run with SDL made unloadable, so a machine with no GPU
/// driver still runs them (goal.md, <c>Zero allocation and benchmark</c>). It replaces the reference ban
/// <c>PresentationArchitectureTests</c> held econ and the benchmark program to before <c>econ bench</c> drew
/// a frame (work/m4-render-core/questions.md, A1), and is the stronger check of the two: it reads what a run
/// really loads rather than what a project file says.
/// </summary>
/// <remarks>
/// A project of its own because <see cref="SdlMadeUnloadable"/> holds for the whole process: every test that
/// draws would fail beside these.
/// </remarks>
[NonParallelizable]
public class WithoutSdlTests
{
    // Design section 9: 0 ok, 4 nothing of that name.
    private const int Ok = 0;

    private const int NothingOfThatName = 4;

    // Design section 9: 3 an engine error.
    private const int EngineError = 3;

    private static readonly TimeSpan BenchmarkTickTimeout = TimeSpan.FromSeconds(30);

    // The negative control: without it every test below would pass on a process that can load SDL perfectly
    // well and prove nothing at all.
    [Test]
    public void App_WithSdlUnloadable_CannotStart() =>
        Assert.That(() => new App(), Throws.TypeOf<DllNotFoundException>());

    [TestCase("info")]
    [TestCase("info", "--json")]
    [TestCase("rules", "samples")]
    [TestCase("rules", "samples", "--json")]
    public void Verb_ThatDrawsNothing_RunsWithSdlUnloadable(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(arguments, output, error, TimeProvider.System);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(exitCode, Is.EqualTo(Ok));
        Assert.That(output.ToString(), Is.Not.Empty);
    }

    /// <summary>
    /// Asking info for the graphics driver is the one thing it does that needs SDL, and the machine that most
    /// needs the answer is the one whose driver will not load: it has to say so and leave an engine error
    /// behind rather than ending the process with an exception nobody reads (.claude/rules/visibility.md,
    /// "Errors say where").
    /// </summary>
    [Test]
    public void InfoGpu_WithSdlUnloadable_SaysSoAndLeavesAnEngineError()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["info", "--gpu", "--json"], output, error, TimeProvider.System);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error.ToString(), Is.Not.Empty);
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>
    /// Reading the reports a crash left draws nothing: whoever reads one is on a machine where a game has
    /// just stopped, which may be a machine with no working graphics driver at all (goal.md, "Agents can
    /// read them"). The folder is empty, which is what matters here: the verb loads what it loads before it
    /// finds anything in it.
    /// </summary>
    [Test]
    public void ReportList_WithSdlUnloadable_ListsTheReportsFolder() =>
        Assert.That(ExitCodeOfTheReportVerb("list"), Is.EqualTo(Ok));

    // Nothing of that name (design section 9: 4), reached without drawing: the folder holds no such report.
    [Test]
    public void ReportRead_WithSdlUnloadable_ReadsInTheReportsFolder() =>
        Assert.That(
            ExitCodeOfTheReportVerb("read", "crash-20261201-000000-0a1b2c"), Is.EqualTo(NothingOfThatName));

    /// <summary>
    /// A moment report is read on a machine with no working graphics driver at all: the player who asked for
    /// it was looking at a window, but whoever reads the bundle afterwards may be an agent on a headless PC
    /// or the owner after the driver that drew it fell over (goal.md, "Listing and reading work after the
    /// game exits, without starting graphics"). The bundle here holds a real manifest, a picture and a save,
    /// so the verb parses one and names the other two rather than only finding an empty folder.
    /// </summary>
    [Test]
    public void ReportListAndRead_OfAMomentBundle_WithSdlUnloadable_GiveTheNoteAndTheEvidence()
    {
        const string TheNote = "the till jammed when I clicked twice";
        var reports = Directory.CreateTempSubdirectory("economicon-moment-without-sdl-").FullName;
        try
        {
            var id = Path.GetFileName(AMomentBundleIn(reports, TheNote));

            var listed = TheReportVerb(["list", "--reports", reports, "--json"], out var listing);
            var read = TheReportVerb(["read", id, "--reports", reports, "--json"], out var bundle);

            using var listingJson = JsonDocument.Parse(listing);
            using var bundleJson = JsonDocument.Parse(bundle);
            Assert.Multiple(() =>
            {
                Assert.That((listed, read), Is.EqualTo((Ok, Ok)));
                Assert.That(
                    listingJson.RootElement.GetProperty("shown")[0].GetProperty("note").GetString(),
                    Is.EqualTo(TheNote));
                Assert.That(
                    bundleJson.RootElement.GetProperty("manifest").GetProperty("note").GetString(),
                    Is.EqualTo(TheNote));
                Assert.That(
                    bundleJson.RootElement.GetProperty("artifacts").EnumerateArray()
                        .Select(file => file.GetProperty("name").GetString()),
                    Does.Contain(MomentReport.PictureFileName).And.Contain(MomentReport.SaveFileName),
                    "the picture and the save are named by their paths, which needs no driver to read");
            });
        }
        finally
        {
            Directory.Delete(reports, recursive: true);
        }
    }

    /// <summary>
    /// One complete bundle, written by the engine's own writer as a game's threads write one. Writing it
    /// here rather than copying a file in is what makes this a reading of a real manifest; what a game does
    /// with the report key is tested where it lives (<c>Economicon.Moments.Tests</c>).
    /// </summary>
    private static string AMomentBundleIn(string reports, string note)
    {
        var within = new MomentReportLimits();
        using var requests = new MomentRequests(reports, TimeProvider.System, within, within.NewRecentLog());
        Assert.That(
            requests.TryBegin(new RunFacts(), new MachineFacts(), out var request, out var refused),
            Is.True,
            refused);
        request!.PictureSelected(new PictureOfTheMoment(91, ShownTick: 7, Views: [], NotWritten: null));
        File.WriteAllText(request.Report.Picture, "a picture of the moment");
        request.PictureWritten(notWritten: null);
        request.StateCopied(new StateOfTheMoment(9, to => to.Write("the world"u8), NotCopied: null));

        requests.Submit(request, note);
        MomentThatEnded? ended = null;
        Assert.That(
            SpinWait.SpinUntil(() => requests.TryTakeWhatEnded(out ended), 30_000),
            Is.True,
            "the report ended");
        Assert.That(ended!.How, Is.EqualTo(HowAMomentEnded.Published), ended.Why);
        return ended.Folder;
    }

    private static int TheReportVerb(string[] arguments, out string printed)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(["report", .. arguments], output, error, TimeProvider.System);
        printed = output.ToString();
        Assert.That(error.ToString(), Is.Empty);
        return exitCode;
    }

    private static int ExitCodeOfTheReportVerb(params string[] arguments)
    {
        var reports = Directory.CreateTempSubdirectory("economicon-without-sdl-").FullName;
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            return Program.Run(
                ["report", .. arguments, "--reports", reports, "--json"],
                output,
                error,
                TimeProvider.System);
        }
        finally
        {
            Directory.Delete(reports, recursive: true);
        }
    }

    // The settings verb reaches the player settings registry, which lives in the presentation assembly SDL
    // is in: an agent must still be able to read and change a player's settings on a machine with no GPU
    // driver, which is what makes the display setting one a screenless tool leaves alone
    // (work/window-settings/progress.md, T7).
    [Test]
    public void SettingsList_WithSdlUnloadable_ListsTheSettingsAWindowIsNotNeededFor()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var folder = Directory.CreateTempSubdirectory("econ-settings-without-sdl-");

        try
        {
            var exitCode = Program.Run(
                ["settings", "list", "--folder", folder.FullName, "--json"], output, error, TimeProvider.System);

            Assert.That(error.ToString(), Is.Empty);
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(output.ToString(), Does.Contain("economicon:window-mode"));
            Assert.That(output.ToString(), Does.Not.Contain("economicon:display"));
            Assert.That(
                output.ToString(),
                Does.Contain("economicon:gpu-driver"),
                "the driver choice is listed where no driver can be named, standing at the system's own pick");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // The benchmark program links econ's scenario code too, so it reaches whatever econ reaches: its own
    // measured tick loads no SDL either.
    [Test]
    public void DiagLoadBenchmark_WithSdlUnloadable_RunsItsTicks()
    {
        var cost = DiagLoadBenchmark.Run(warmUpTicks: 1, measuredTicks: 1);

        Assert.That(cost.Median, Is.GreaterThan(TimeSpan.Zero).And.LessThan(BenchmarkTickTimeout));
    }
}
