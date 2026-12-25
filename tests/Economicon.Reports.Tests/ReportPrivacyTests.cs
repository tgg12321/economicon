// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a report never carries, whatever the run it came from had in reach: the name of the person at the PC,
/// their home folder, the name of the machine, and a secret the run was holding (goal.md, "Private by
/// default"). A report is a file the owner may send on, so each is looked for in every file of the report -
/// the manifest, the log beside it, and the copy of the commands - of a crash report and of the whole bundle
/// a moment report is alike.
/// </summary>
public class ReportPrivacyTests
{
    /// <summary>
    /// A token of the shape a run guards its control listener with (<c>Economicon.Cli.ConnectionFile</c>).
    /// </summary>
    private static readonly string AControlToken =
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    /// <summary>What the save a report names as the way back holds, so that a reader can tell it was read.</summary>
    private const string TheWorldBeforeTheTillJammed = "the world as it was before the till jammed";

    /// <summary>The run had the private text in the case the system itself gives it in.</summary>
    private const string TheCaseTheSystemGivesIt = "as the system gives it";

    /// <summary>
    /// The run had the same text in another case. Where the system ignores case - Windows, macOS - that is
    /// the same folder, the same signed-in person and the same machine, reached by a game, a mod or a command
    /// line that wrote it however it was given, so a report must keep it out just the same.
    /// </summary>
    private const string AnotherCase = "in another case";

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-crash-privacy-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [TestCase(TheCaseTheSystemGivesIt)]
    [TestCase(AnotherCase)]
    public void Write_ForARunWithTheNameOfThePersonAtThePcInReach_HoldsItInNoFile(string whatCase)
    {
        var name = AsTheRunHadIt(whatCase, Environment.UserName);

        var report = AReportOfARunThatHad(name);

        Assert.That(report, Has.None.Contains(name));
    }

    [TestCase(TheCaseTheSystemGivesIt)]
    [TestCase(AnotherCase)]
    public void Write_ForARunWithItsHomeFolderInReach_HoldsItInNoFile(string whatCase)
    {
        var home = AsTheRunHadIt(
            whatCase, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

        var report = AReportOfARunThatHad(home);

        Assert.That(report, Has.None.Contains(home));
    }

    [TestCase(TheCaseTheSystemGivesIt)]
    [TestCase(AnotherCase)]
    public void Write_ForARunWithTheNameOfTheMachineInReach_HoldsItInNoFile(string whatCase)
    {
        var machine = AsTheRunHadIt(whatCase, Environment.MachineName);

        var report = AReportOfARunThatHad(machine);

        Assert.That(report, Has.None.Contains(machine));
    }

    // What took the home folder's place, so that a report still says a path was under it: the point is a
    // report a reader can follow, not one with holes in it.
    [TestCase(TheCaseTheSystemGivesIt)]
    [TestCase(AnotherCase)]
    public void Write_ForARunWithItsHomeFolderInReach_NamesItAsTheHomeFolderInstead(string whatCase)
    {
        var home = AsTheRunHadIt(
            whatCase, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

        var report = AReportOfARunThatHad(home);

        Assert.That(report, Has.Some.Contains(PrivateText.HomeFolder));
    }

    /// <summary>
    /// The evidence of a report arrives in pieces - a ring hands over its two halves, a copy a buffer at a
    /// time - and a piece may end in the middle of a path. The bytes that may be the start of one are held
    /// back until what follows decides, so a path split between two writes is still replaced.
    /// </summary>
    [TestCase(TheCaseTheSystemGivesIt)]
    [TestCase(AnotherCase)]
    public void Write_WhereAPathIsSplitBetweenTwoWrites_StillReplacesIt(string whatCase)
    {
        var home = AsTheRunHadIt(
            whatCase, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        var named = Encoding.UTF8.GetBytes(home + Path.AltDirectorySeparatorChar + "harvest.esav");
        var into = new MemoryStream();

        using (var file = new WithoutPrivateText(into, PrivateText.OfThisMachine()))
        {
            file.Write(named.AsSpan(0, 5));
            file.Write(named.AsSpan(5));
        }

        Assert.That(
            Encoding.UTF8.GetString(into.ToArray()),
            Is.EqualTo(PrivateText.HomeFolder + Path.AltDirectorySeparatorChar + "harvest.esav"));
    }

    /// <summary>
    /// What was held back is written when the file closes: a file whose last bytes look like the start of a
    /// path was never holding that path, and losing them would lose the evidence.
    /// </summary>
    [Test]
    public void Write_WhereTheLastBytesLookLikeTheStartOfAPath_WritesThemAllTheSame()
    {
        var beginningOfTheHomeFolder =
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)[..4];
        var into = new MemoryStream();

        using (var file = new WithoutPrivateText(into, PrivateText.OfThisMachine()))
        {
            file.Write(Encoding.UTF8.GetBytes(beginningOfTheHomeFolder));
        }

        Assert.That(Encoding.UTF8.GetString(into.ToArray()), Is.EqualTo(beginningOfTheHomeFolder));
    }

    [Test]
    public void Write_ForARunHoldingAControlToken_HoldsItInNoFile()
    {
        var report = AReportOfARunThatHad(AControlToken, aSecretTheRunWasKeeping: AControlToken);

        Assert.That(report, Has.None.Contains(AControlToken));
    }

    /// <summary>
    /// A secret is kept out as it was handed over and in no other case, on every system. A token is random
    /// bytes written as text, where a letter in the other case is a different token that this run never held,
    /// so folding its case would cost a report evidence and keep nothing more out of it.
    /// </summary>
    [Test]
    public void Write_ForARunHoldingAControlToken_StillHoldsWhatDiffersFromItOnlyInCase()
    {
        var notThisRunsToken = TheOtherCaseOf(AControlToken);

        var report = AReportOfARunThatHad(notThisRunsToken, aSecretTheRunWasKeeping: AControlToken);

        Assert.That(report, Has.Some.Contains(notThisRunsToken));
    }

    /// <summary>
    /// A path the run wrote with the other kind of separator is still a path under one of those folders: both
    /// are separators on Windows, and a game, a mod or a command line hands over whichever it was given.
    /// </summary>
    [TestCase(TheCaseTheSystemGivesIt)]
    [TestCase(AnotherCase)]
    public void Write_WhereTheRunNamedItsSaveWithTheOtherSeparator_StillNamesItUnderAFolder(string whatCase)
    {
        var save = AsTheRunHadIt(
            whatCase,
            Path.Combine(_reports, "harvest.esav")
                .Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        using var writer = new CrashReport(
            _reports, TimeProvider.System, () => 1309, recentLog: null, ReportTimeLimit.Default);

        var written = writer.Write(
            new CrashedRun(new RunFacts()) { LastGoodSave = save },
            "simulation",
            new InvalidOperationException("the till jammed"));

        var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(written, CrashReport.FileName)))
            .RootElement;
        Assert.That(report.GetProperty("lastGoodSave").GetString(), Does.StartWith("<"));
    }

    /// <summary>
    /// A report holds its own files beside its manifest and names everything else under the name of a folder,
    /// so a report that is moved - sent on, or carried to another PC - is still a report somebody can follow
    /// (goal.md, "Private by default").
    /// </summary>
    [Test]
    public void Write_AReportMovedSomewhereElse_StillReadsEverythingItNames()
    {
        var save = Path.Combine(_reports, "harvest.esav");
        File.WriteAllText(save, TheWorldBeforeTheTillJammed);
        var commands = Path.Combine(_reports, "harvest.ecmd");
        File.WriteAllText(commands, "ECMD the commands of that run");
        var recent = new RecentLines(byteCapacity: 8 * 1024, lineCapacity: 32);
        using var log = new JsonLinesLog(
            Stream.Null, world: 1, LogLevel.Information, linesPerTick: 1_000, recent);
        log.CreateLogger("tilly.tills").Write(LogLevel.Warning, "the till jammed");
        using var writer = new CrashReport(
            _reports, TimeProvider.System, () => 1309, recent, ReportTimeLimit.Default);
        var run = new CrashedRun(new RunFacts())
        {
            LastGoodSave = save,
            CommandLog = new CommandLogBeingWritten(commands, () => { }),
        };

        var written = writer.Write(run, "simulation", new InvalidOperationException("the till jammed"));

        var moved = Path.Combine(
            Directory.CreateDirectory(Path.Combine(_reports, "sent-on")).FullName,
            Path.GetFileName(written));
        Directory.Move(written, moved);
        var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(moved, CrashReport.FileName)))
            .RootElement;
        var named = report.GetProperty("lastGoodSave").GetString()!;
        Assert.Multiple(() =>
        {
            Assert.That(
                File.ReadAllText(FileOfTheReport(moved, report, "recentLog")),
                Does.Contain("the till jammed"),
                "the log it names sits beside its manifest");
            Assert.That(
                File.ReadAllText(FileOfTheReport(moved, report, "commandLog")),
                Does.Contain("ECMD"),
                "so does the copy of the commands");
            Assert.That(named, Does.StartWith("<"), "the way back is named under a folder, not from the disk");
            Assert.That(
                File.ReadAllText(ReportedPath.OnThisMachine(named)),
                Is.EqualTo(TheWorldBeforeTheTillJammed),
                "and a reader on this machine still finds the save");
        });
    }

    /// <summary>
    /// The private text as the run had it. Where the system ignores case, another case of it names the same
    /// folder, person or machine and a report must keep it out all the same; where the system does not -
    /// Linux, where two cases are two folders and two users - there is no other case of them to have, and
    /// the case-differing case of a test here is the plain one again.
    /// </summary>
    private static string AsTheRunHadIt(string whatCase, string text) =>
        string.Equals(whatCase, AnotherCase, StringComparison.Ordinal) && PrivateText.TheSystemIgnoresCase
            ? TheOtherCaseOf(text)
            : text;

    // The same text in another case: upper-cased, or lower-cased where it already is upper.
    private static string TheOtherCaseOf(string text) =>
        text.Equals(text.ToUpperInvariant(), StringComparison.Ordinal)
            ? text.ToLowerInvariant()
            : text.ToUpperInvariant();

    /// <summary>
    /// A complete moment report, every byte of it scanned for the token the run was holding: the manifest,
    /// the note the player typed, the picture, the save and the copy of the run's own log. A moment report is
    /// the one the owner means to send on, so this is the bundle a token must never be in (goal.md, "Control
    /// credentials and per-run authentication tokens never enter the bundle").
    /// </summary>
    [Test]
    public void Submit_ForARunHoldingAControlToken_WritesNoFileOfTheBundleHoldingIt()
    {
        var bundle = ACompleteMomentBundleOfARunThatHad(AControlToken, aSecretTheRunWasKeeping: AControlToken);

        Assert.That(BytesOfEveryFileIn(bundle), Has.None.Contains(AControlToken));
    }

    /// <summary>
    /// The negative control: without the handover the same bundle does hold what the run had in reach, so
    /// the test above is about the keeping out and not about a bundle the token never reached.
    /// </summary>
    [Test]
    public void Submit_ForARunThatHandedOverNoSecret_StillHoldsWhatItHadInReach()
    {
        var bundle = ACompleteMomentBundleOfARunThatHad(AControlToken);

        Assert.That(BytesOfEveryFileIn(bundle), Has.Some.Contains(AControlToken));
    }

    /// <summary>Every file of a bundle as text, so a token is looked for in all of them and not one.</summary>
    private static List<string> BytesOfEveryFileIn(string bundle)
    {
        var files = Directory.GetFiles(bundle);
        Assert.That(
            files.Select(Path.GetFileName),
            Is.EquivalentTo(new[]
            {
                MomentReport.FileName,
                MomentReport.PictureFileName,
                MomentReport.SaveFileName,
                MomentReport.LogFileName,
            }),
            "a complete bundle: the manifest and all three pieces of evidence");
        return [.. files.Select(File.ReadAllText)];
    }

    /// <summary>
    /// One complete moment report, from the press to the published bundle, of a run with
    /// <paramref name="inReach"/> in the three places a report takes text from something other than itself:
    /// a line of the run's log, the note the player typed, and what the run says it is.
    /// </summary>
    private string ACompleteMomentBundleOfARunThatHad(
        string inReach, string? aSecretTheRunWasKeeping = null)
    {
        var within = new MomentReportLimits();
        var recent = within.NewRecentLog();
        using var log = new JsonLinesLog(
            Stream.Null, world: 1, LogLevel.Information, linesPerTick: 1_000, recent);
        log.CreateLogger("tilly.tills").Write(LogLevel.Warning, "the till jammed over " + inReach);

        using var requests = new MomentRequests(_reports, TimeProvider.System, within, recent);
        if (aSecretTheRunWasKeeping is not null)
        {
            requests.KeepOutOfReports(aSecretTheRunWasKeeping);
        }

        requests.TryBegin(
            new RunFacts { Game = "the till over " + inReach }, new MachineFacts(), out var request, out _);
        request!.PictureSelected(new PictureOfTheMoment(91, ShownTick: 7, Views: [], NotWritten: null));
        File.WriteAllText(request.Report.Picture, "a picture of the moment");
        request.PictureWritten(notWritten: null);
        request.StateCopied(
            new StateOfTheMoment(9, to => to.Write(Encoding.UTF8.GetBytes("the world at tick 9")), null));

        requests.Submit(request, "the till jammed while I was reading " + inReach);
        MomentThatEnded? ended = null;
        Assert.That(
            SpinWait.SpinUntil(() => requests.TryTakeWhatEnded(out ended), 30_000),
            Is.True,
            "the report ended");
        Assert.That(ended!.How, Is.EqualTo(HowAMomentEnded.Published), ended.Why);
        return ended.Folder;
    }

    private static string FileOfTheReport(string folder, JsonElement report, string evidence) =>
        Path.Combine(folder, report.GetProperty(evidence).GetProperty("file").GetString()!);

    /// <summary>
    /// The text of every file of one report, written from a run that had <paramref name="inReach"/> in the
    /// three places a report takes text from something other than itself: a line of the run's log, the
    /// message of the error it died on, and the commands it was recording.
    /// </summary>
    private List<string> AReportOfARunThatHad(string inReach, string? aSecretTheRunWasKeeping = null)
    {
        var recent = new RecentLines(byteCapacity: 8 * 1024, lineCapacity: 32);
        using var log = new JsonLinesLog(
            Stream.Null, world: 1, LogLevel.Information, linesPerTick: 1_000, recent);
        log.CreateLogger("tilly.tills").Write(LogLevel.Warning, "the till jammed over " + inReach);
        var commands = Path.Combine(_reports, "harvest.ecmd");
        File.WriteAllText(commands, "ECMD recorded while reading " + inReach);

        using var writer = new CrashReport(
            _reports, TimeProvider.System, () => 1309, recent, ReportTimeLimit.Default);
        if (aSecretTheRunWasKeeping is not null)
        {
            writer.KeepOut(aSecretTheRunWasKeeping);
        }

        var run = new CrashedRun(new RunFacts())
        {
            LastGoodSave = Path.Combine(_reports, "harvest.esav"),
            CommandLog = new CommandLogBeingWritten(commands, () => { }),
        };
        var written = writer.Write(run, "simulation", new InvalidOperationException("no " + inReach));

        return [.. Directory.GetFiles(written).Select(File.ReadAllText)];
    }
}
