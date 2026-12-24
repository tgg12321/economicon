// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a report never carries, whatever the run it came from had in reach: the name of the person at the PC,
/// their home folder, the name of the machine, and a secret the run was holding (goal.md, "Private by
/// default"). A report is a file the owner may send on, so each is looked for in every file of the report -
/// the manifest, the log beside it, and the copy of the commands.
/// </summary>
public class ReportPrivacyTests
{
    /// <summary>A token of the shape a run guards its control listener with (<c>Economicon.Cli.ConnectionFile</c>).</summary>
    private static readonly string AControlToken =
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-crash-privacy-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [Test]
    public void Write_ForARunWithTheNameOfThePersonAtThePcInReach_HoldsItInNoFile()
    {
        var report = AReportOfARunThatHad(Environment.UserName);

        Assert.That(report, Has.None.Contains(Environment.UserName));
    }

    [Test]
    public void Write_ForARunWithItsHomeFolderInReach_HoldsItInNoFile()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var report = AReportOfARunThatHad(home);

        Assert.That(report, Has.None.Contains(home));
    }

    [Test]
    public void Write_ForARunWithTheNameOfTheMachineInReach_HoldsItInNoFile()
    {
        var report = AReportOfARunThatHad(Environment.MachineName);

        Assert.That(report, Has.None.Contains(Environment.MachineName));
    }

    // What took the home folder's place, so that a report still says a path was under it: the point is a
    // report a reader can follow, not one with holes in it.
    [Test]
    public void Write_ForARunWithItsHomeFolderInReach_NamesItAsTheHomeFolderInstead()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var report = AReportOfARunThatHad(home);

        Assert.That(report, Has.Some.Contains(PrivateText.HomeFolder));
    }

    [Test]
    public void Write_ForARunHoldingAControlToken_HoldsItInNoFile()
    {
        var report = AReportOfARunThatHad(AControlToken, aSecretTheRunWasKeeping: AControlToken);

        Assert.That(report, Has.None.Contains(AControlToken));
    }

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

        var run = new CrashedRun(new CrashFacts())
        {
            LastGoodSave = Path.Combine(_reports, "harvest.esav"),
            CommandLog = new CommandLogBeingWritten(commands, () => { }),
        };
        var written = writer.Write(run, "simulation", new InvalidOperationException("no " + inReach));

        return [.. Directory.GetFiles(written).Select(File.ReadAllText)];
    }
}
