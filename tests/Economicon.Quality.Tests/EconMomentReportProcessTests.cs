// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Reports;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The built <c>econ</c>, started as a process, reading complete moment reports the engine's own writer
/// wrote: the game that wrote them is gone by the time the reading starts, nothing is serving and no
/// connection file is anywhere, which is the whole way an agent goes after a player has reported a moment
/// (goal.md, "Agents find, list and read reports"). What each command prints is tested in-process
/// (<c>ReportCommandTests</c>); only here is it seen on real bundles, across two processes, which stream gets
/// what and what the reading process exits with. That it needs no graphics at all is
/// <c>WithoutSdlTests</c>'s to prove, on a process where SDL cannot be loaded.
/// </summary>
[Category("Slow")]
public class EconMomentReportProcessTests
{
    // Design section 9: 0 ok, 2 usage error, 4 nothing of that name.
    private const int Ok = 0;

    private const int UsageError = 2;

    private const int NothingOfThatName = 4;

    /// <summary>The publication the picture drew, which the save stands two ticks past.</summary>
    private const int ThePictureTick = 7;

    private const int TheSaveTick = 9;

    /// <summary>What two players typed, one a report, so a listing is read by what each says and not by id.</summary>
    private static readonly string[] TheTwoNotes =
        ["the till jammed when I clicked twice", "and the mill stalled a minute later"];

    /// <summary>Reading a bundle takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // Started through dotnet, as EconReportProcessTests starts it: econ's own launcher looks for a global
    // .NET install, not for the dotnet on the path.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-econ-moment-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    // A game whose player has never reported a moment: a folder with nothing in it is no error at all.
    [Test]
    public async Task ReportList_OfAFolderNoMomentHasBeenReportedIn_IsNoReportsAndNoError()
    {
        var econ = await RunEconAsync("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(econ.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardError, Is.Empty);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(listed.RootElement.GetProperty("shown").GetArrayLength(), Is.Zero);
        });
    }

    [Test]
    public async Task ReportList_AfterTwoMomentsWereReported_NamesBothWithTheNoteAndTheTicksOfEach()
    {
        AMomentReported(TheTwoNotes[0]);
        AMomentReported(TheTwoNotes[1]);

        var econ = await RunEconAsync("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(econ.StandardOutput);
        var reports = listed.RootElement.GetProperty("shown");
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardError, Is.Empty);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(
                TextIn(reports, "kind"),
                Has.All.EqualTo("moment"),
                "both are moments the player asked for, and neither a crash");
            Assert.That(
                TextIn(reports, "note"),
                Is.EquivalentTo(TheTwoNotes));
            Assert.That(
                reports.EnumerateArray().Select(static one => one.GetProperty("pictureTick").GetInt64()),
                Has.All.EqualTo(ThePictureTick));
            Assert.That(
                reports.EnumerateArray().Select(static one => one.GetProperty("saveTick").GetInt64()),
                Has.All.EqualTo(TheSaveTick));
        });
    }

    [Test]
    public async Task ReportList_AskedForOneOfTwoMoments_IsThatOneReportAndTheTotalOfTwo()
    {
        AMomentReported("the till jammed");
        AMomentReported("the mill stalled");

        var econ = await RunEconAsync(
            "report", "list", "--reports", _reports, "--limit", "1", "--skip", "1", "--json");

        using var listed = JsonDocument.Parse(econ.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(listed.RootElement.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
            Assert.That(listed.RootElement.GetProperty("shown").GetArrayLength(), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// The whole of one real bundle, read by id: the manifest the engine wrote, the note as the player
    /// submitted it, the records of the log beside it, and the picture and the save named by their paths
    /// rather than printed as bytes.
    /// </summary>
    [Test]
    public async Task ReportRead_ByTheIdOfARealBundle_GivesTheManifestTheNoteAndThePathsOfTheEvidence()
    {
        const string TheNote = "the till jammed when I clicked twice";
        var folder = AMomentReported(TheNote);

        var econ = await RunEconAsync(
            "report", "read", Path.GetFileName(folder), "--reports", _reports, "--json");

        using var read = JsonDocument.Parse(econ.StandardOutput);
        var manifest = read.RootElement.GetProperty("manifest");
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardError, Is.Empty);
            Assert.That(read.RootElement.GetProperty("finished").GetBoolean(), Is.True);
            Assert.That(manifest.GetProperty("kind").GetString(), Is.EqualTo("moment"));
            Assert.That(manifest.GetProperty("note").GetString(), Is.EqualTo(TheNote));
            Assert.That(
                manifest.GetProperty("save").GetProperty("ticksAfterThePicture").GetInt64(),
                Is.EqualTo(TheSaveTick - ThePictureTick));
            Assert.That(
                read.RootElement.GetProperty("recentLog").GetProperty("shown")[0]
                    .GetProperty("message").GetString(),
                Is.EqualTo(TheLineTheRunLogged));
            Assert.That(
                NamesIn(read.RootElement.GetProperty("artifacts")),
                Is.EquivalentTo(new[]
                {
                    MomentReport.PictureFileName,
                    MomentReport.SaveFileName,
                    MomentReport.LogFileName,
                }),
                "the manifest is printed; the picture, the save and the log are named by their paths");
        });
    }

    /// <summary>
    /// A bundle carried off somewhere else - sent on, or moved beside the save it names - read by the folder
    /// it is in, under whatever name it has there and with no reports folder named at all.
    /// </summary>
    [Test]
    public async Task ReportRead_ByTheFolderOfABundleMovedElsewhere_ReadsItThere()
    {
        const string TheNote = "the price went to 0";
        var moved = Path.Combine(_reports, "the moment I sent on");
        Directory.Move(AMomentReported(TheNote), moved);

        var econ = await RunEconAsync("report", "read", moved, "--json");

        using var read = JsonDocument.Parse(econ.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardError, Is.Empty);
            Assert.That(read.RootElement.GetProperty("id").GetString(), Is.EqualTo("the moment I sent on"));
            Assert.That(
                read.RootElement.GetProperty("manifest").GetProperty("note").GetString(),
                Is.EqualTo(TheNote),
                "a bundle is read wherever it now is, and names nothing outside itself");
        });
    }

    [Test]
    public async Task ReportRead_ByAnIdNoMomentHas_SaysSoOnTheErrorOutputAndPrintsNothing()
    {
        const string NoSuchReport = "moment-20261201-000000-0a1b2c";

        var econ = await RunEconAsync("report", "read", NoSuchReport, "--reports", _reports, "--json");

        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(NothingOfThatName));
            Assert.That(econ.StandardError, Does.Contain(NoSuchReport));
            Assert.That(econ.StandardOutput, Is.Empty);
        });
    }

    /// <summary>
    /// A bundle whose manifest was overwritten with something that is no manifest: the file the command line
    /// named is the answer, which is a usage error. The listing still names it, with the reason beside it, so
    /// a reader looking for the one report that matters does not lose the rest over the worst of them.
    /// </summary>
    [Test]
    public async Task ReportReadAndList_OfADamagedBundle_RefuseTheReadAndStillListIt()
    {
        var folder = AMomentReported("the till jammed");
        await File.WriteAllTextAsync(
            Path.Combine(folder, MomentReport.FileName), "this is not a manifest");

        var read = await RunEconAsync(
            "report", "read", Path.GetFileName(folder), "--reports", _reports, "--json");
        var listed = await RunEconAsync("report", "list", "--reports", _reports, "--json");

        using var listing = JsonDocument.Parse(listed.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(read.ExitCode, Is.EqualTo(UsageError));
            Assert.That(read.StandardError, Does.Contain(MomentReport.FileName));
            Assert.That(read.StandardOutput, Is.Empty);
            Assert.That(listed.ExitCode, Is.EqualTo(Ok), listed.StandardError);
            Assert.That(listing.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(
                listing.RootElement.GetProperty("shown")[0].GetProperty("problem").GetString(),
                Is.Not.Null.And.Not.Empty);
        });
    }

    /// <summary>
    /// A folder a request was still collecting into when the game went: the manifest is written last and
    /// whole, so a folder without one was never a finished report. Reading it says so and still names the
    /// evidence that did reach the folder, and a listing says the same rather than losing the bundle.
    /// </summary>
    [Test]
    public async Task ReportRead_OfABundleTheGameNeverFinished_SaysSoAndStillNamesWhatIsThere()
    {
        var folder = AMomentReported("the till jammed");
        File.Delete(Path.Combine(folder, MomentReport.FileName));

        var econ = await RunEconAsync(
            "report", "read", Path.GetFileName(folder), "--reports", _reports, "--json");

        using var read = JsonDocument.Parse(econ.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok), econ.StandardError);
            Assert.That(read.RootElement.GetProperty("finished").GetBoolean(), Is.False);
            Assert.That(read.RootElement.GetProperty("manifest").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(read.RootElement.GetProperty("problem").GetString(), Is.Not.Null.And.Not.Empty);
            Assert.That(
                NamesIn(read.RootElement.GetProperty("artifacts")),
                Does.Contain(MomentReport.PictureFileName).And.Contain(MomentReport.SaveFileName));
        });
    }

    /// <summary>
    /// The state behind a reported moment, read by the commands the format document names. The save in a
    /// bundle is an ordinary save, so a read gives its path, a run restores it into the world the same
    /// content builds and keeps that world, and <c>econ inspect</c> answers on it - the established
    /// state-inspection path, over a bundle on disk and three processes that never saw the game
    /// (goal.md, "Agents find, list and read reports through econ as JSON").
    /// </summary>
    [Test]
    public async Task TheSaveInABundle_LoadedByARunAndInspected_AnswersOnTheWorldTheMomentWasTakenFrom()
    {
        using var folder = ScratchFolder.Create();
        var saved = folder.PathOf("the-world.esav");
        var played = await RunEconAsync(
            "run", DiagLoadScenario, "--runs", folder.PathOf("runs"), "--save", saved, "--threads", "1");
        Assert.That(played.ExitCode, Is.EqualTo(Ok), played.StandardError);

        var bundle = AMomentReported(
            TheTwoNotes[0],
            new StateOfTheMoment(TheTicksTheScenarioPlays, to => to.Write(File.ReadAllBytes(saved)), null));

        var read = await RunEconAsync(
            "report", "read", Path.GetFileName(bundle), "--reports", _reports, "--json");
        using var what = JsonDocument.Parse(read.StandardOutput);
        var save = ThePathOf(what.RootElement.GetProperty("artifacts"), MomentReport.SaveFileName);

        var again = folder.PathOf("again");
        var restored = await RunEconAsync(
            "run", DiagLoadScenario, "--runs", again, "--load", save, "--snapshot", "--threads", "1");
        var inspected = await RunEconAsync(
            "inspect", Path.Combine(Directory.GetDirectories(again).Single(), RunSnapshotFileName), "--json");

        using var state = JsonDocument.Parse(inspected.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(read.ExitCode, Is.EqualTo(Ok), read.StandardError);
            Assert.That(restored.ExitCode, Is.EqualTo(Ok), restored.StandardError);
            Assert.That(inspected.ExitCode, Is.EqualTo(Ok), inspected.StandardError);
            Assert.That(inspected.StandardError, Is.Empty);
            Assert.That(
                state.RootElement.GetProperty("tick").GetInt64(),
                Is.EqualTo(TheTicksTheScenarioPlays * 2),
                "the run played its own ticks on from the moment's tick, and not from nothing");
            Assert.That(
                state.RootElement.GetProperty("stores").GetProperty("total").GetInt64(),
                Is.GreaterThan(0),
                "with the stores the moment's save carried, each with its own hash");
        });
    }

    /// <summary>The one line the run logged, which the copy in the bundle holds and a read prints.</summary>
    private const string TheLineTheRunLogged = "the till posted a sale";

    /// <summary>
    /// The engine's own scenario, out of the checkout these tests were built in: a world built in a moment,
    /// whose save is an ordinary save of an ordinary world.
    /// </summary>
    private static readonly string DiagLoadScenario =
        Path.Combine(Worktree.Root, "scenarios", "diag-load.json");

    /// <summary>
    /// How many ticks that scenario plays, which is the tick its save stands at. A run given that save plays
    /// the same ticks again from there, so the world it keeps stands at twice this: that is what says the
    /// save was restored and not ignored.
    /// </summary>
    private const int TheTicksTheScenarioPlays = 10;

    /// <summary>The world a run was asked to keep, which econ inspect answers on (Economicon.Cli.RunFiles).</summary>
    private const string RunSnapshotFileName = "world.snapshot";

    private static string ThePathOf(JsonElement artifacts, string name) =>
        artifacts.EnumerateArray()
            .Single(file => string.Equals(file.GetProperty("name").GetString(), name, StringComparison.Ordinal))
            .GetProperty("path")
            .GetString()!;

    private static string[] NamesIn(JsonElement artifacts) =>
        [.. artifacts.EnumerateArray().Select(static file => file.GetProperty("name").GetString()!)];

    private static string[] TextIn(JsonElement reports, string field) =>
        [.. reports.EnumerateArray().Select(one => one.GetProperty(field).GetString()!)];

    /// <summary>
    /// One complete bundle, written by the engine's own writer from a press through to the published folder,
    /// as a game's three threads write one. Written here and not by a game, because what a game does with
    /// the key is tested where it lives (<c>Economicon.Moments.Tests</c>) and what is tested here is the
    /// reading of a finished bundle by a process that never saw the game.
    /// </summary>
    private string AMomentReported(string note, StateOfTheMoment? state = null)
    {
        var within = new MomentReportLimits();
        var recent = within.NewRecentLog();
        using var log = new JsonLinesLog(
            Stream.Null, world: 1, LogLevel.Information, linesPerTick: 1_000, recent);
        log.CreateLogger("tilly.tills").Write(LogLevel.Information, TheLineTheRunLogged);

        using var requests = new MomentRequests(_reports, TimeProvider.System, within, recent);
        Assert.That(
            requests.TryBegin(
                new RunFacts { Game = "the till 1.4.0", Packs = [new VersionedId("sample", "1.0.0")] },
                new MachineFacts(),
                out var request,
                out var refused),
            Is.True,
            refused);
        request!.PictureSelected(
            new PictureOfTheMoment(91, ShownTick: ThePictureTick, Views: [], NotWritten: null));
        File.WriteAllText(request.Report.Picture, "a picture of the moment");
        request.PictureWritten(notWritten: null);
        request.StateCopied(
            state ?? new StateOfTheMoment(
                TheSaveTick, to => to.Write(Encoding.UTF8.GetBytes("the world at tick 9")), null));

        requests.Submit(request, note);
        MomentThatEnded? ended = null;
        Assert.That(
            SpinWait.SpinUntil(() => requests.TryTakeWhatEnded(out ended), 30_000),
            Is.True,
            "the report ended");
        Assert.That(ended!.How, Is.EqualTo(HowAMomentEnded.Published), ended.Why);
        return ended.Folder;
    }

    private static Task<CommandResult> RunEconAsync(params string[] arguments) =>
        Command.RunAsync(AppContext.BaseDirectory, RunTimeout, "dotnet", [Econ, .. arguments]);
}
