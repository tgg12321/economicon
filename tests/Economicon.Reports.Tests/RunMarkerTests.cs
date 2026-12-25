// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// The file a run leaves behind while it is running, which is all a later start has to go on when a run was
/// killed, lost its power or crashed where no code could catch it: it holds what that run's report is made
/// of, and it says which process and which machine it belonged to.
/// </summary>
public class RunMarkerTests
{
    private static readonly CrashFacts WhatTheRunHadLoaded = new()
    {
        Game = "1.4.0",
        Mods = [new VersionedId("till", "2.0.0")],
        Packs = [new VersionedId("base", "1.0.0"), new VersionedId("winter", "0.3.0")],
        ContentFingerprint = "3f9c1a",
    };

    private static readonly MachineFacts TheMachine = new()
    {
        System = "Windows 11",
        Processor = "a processor, x64, 16 logical processors",
        Memory = "32,000 MiB available to this process",
        GraphicsDevice = "a graphics device",
        GraphicsDriver = "a driver",
    };

    [Test]
    public void Parse_OfAMarkerARunWrote_ReadsBackEverythingItsReportIsMadeOf()
    {
        var written = AMarkerOfThisRun();

        var read = RunMarker.Parse(Rendered(written));

        Assert.That(read, Is.Not.Null);
        Assert.Multiple(() =>
        {
            // Field by field: two lists with the same content in them are two lists to a record's own
            // equality, which compares the arrays themselves.
            Assert.That(read!.Facts.Game, Is.EqualTo(WhatTheRunHadLoaded.Game));
            Assert.That(read.Facts.Mods, Is.EqualTo(WhatTheRunHadLoaded.Mods));
            Assert.That(read.Facts.Packs, Is.EqualTo(WhatTheRunHadLoaded.Packs));
            Assert.That(
                read.Facts.ContentFingerprint, Is.EqualTo(WhatTheRunHadLoaded.ContentFingerprint));
            Assert.That(read.Machine, Is.EqualTo(TheMachine));
            Assert.That(read.LogFile, Is.EqualTo(written.LogFile));
            Assert.That(read.LastGoodSave, Is.EqualTo(written.LastGoodSave));
            Assert.That(read.Engine, Is.EqualTo(written.Engine));
            Assert.That(read.ProcessId, Is.EqualTo(Environment.ProcessId));
            Assert.That(read.ProcessStartedAt, Is.EqualTo(written.ProcessStartedAt));
            Assert.That(read.MachineFingerprint, Is.EqualTo(written.MachineFingerprint));
        });
    }

    // A run with nothing loaded and nothing saved - a tool, or a game before its content - still leaves a
    // marker, so that no later start has to deal with there being none.
    [Test]
    public void Parse_OfAMarkerOfARunThatHadLoadedNothing_ReadsItAllTheSame()
    {
        var written = RunMarker.OfThisRun(new CrashedRun(new CrashFacts()), logFile: null);

        var read = RunMarker.Parse(Rendered(written));

        Assert.That(read, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(read!.Facts.Packs, Is.Empty);
            Assert.That(read.LogFile, Is.Null);
            Assert.That(read.LastGoodSave, Is.Null);
            Assert.That(read.ProcessId, Is.EqualTo(Environment.ProcessId));
        });
    }

    /// <summary>
    /// A marker nobody here wrote. A reports folder a game named may be shared or synchronised, and a file
    /// of another shape in it must leave a start with nothing to claim rather than a report it made up.
    /// </summary>
    [TestCase("")]
    [TestCase("not json at all")]
    [TestCase("[]")]
    [TestCase("{}")]
    [TestCase("""{"formatVersion": 1}""")]
    [TestCase("""{"formatVersion": 1, "processId": 7}""")]
    public void Parse_OfAFileThatIsNoMarkerOfThisShape_ReadsNothing(string file)
    {
        Assert.That(RunMarker.Parse(Encoding.UTF8.GetBytes(file)), Is.Null);
    }

    // A later build may move a field or drop one; a reader that went by the fields alone would read such a
    // marker as if this build had written it.
    [Test]
    public void Parse_OfAMarkerOfAnotherFormat_ReadsNothing()
    {
        var another = Encoding.UTF8.GetString(Rendered(AMarkerOfThisRun()))
            .Replace(
                $"\"formatVersion\": {RunMarker.FormatVersion}",
                $"\"formatVersion\": {RunMarker.FormatVersion + 1}",
                StringComparison.Ordinal);

        Assert.That(RunMarker.Parse(Encoding.UTF8.GetBytes(another)), Is.Null);
    }

    /// <summary>
    /// A report is a file the owner may send on, and the marker sits in the folder reports go in: the
    /// machine it names is a fingerprint of this one, never its name (goal.md, "Private by default").
    /// </summary>
    [Test]
    public void MachineFingerprint_OfThisMachine_IsTheSameEveryTimeAndIsNotTheMachinesName()
    {
        var fingerprint = RunMarker.FingerprintOfThisMachine();

        Assert.Multiple(() =>
        {
            Assert.That(fingerprint, Is.EqualTo(RunMarker.FingerprintOfThisMachine()));
            Assert.That(fingerprint, Is.Not.Empty);
            Assert.That(
                fingerprint,
                Does.Not.Contain(Environment.MachineName).IgnoreCase,
                "a crash report must hold no machine name");
        });
    }

    /// <summary>
    /// Whether the run a marker belongs to is still going. A start claims only a marker whose run is gone:
    /// claiming a live run's would write a report of a crash that never happened.
    /// </summary>
    [Test]
    public void IsStillRunning_OfTheProcessThatWroteIt_IsTrue()
    {
        Assert.That(AMarkerOfThisRun().IsStillRunning(), Is.True);
    }

    // A process id is given out again once the process it named is gone, and on a machine that has been up
    // for weeks it will have been. A marker whose id belongs to another run now is a marker of a run that
    // ended, not of the run holding that id.
    [Test]
    public void IsStillRunning_OfAProcessIdGivenOutAgainSinceTheMarkerWasWritten_IsFalse()
    {
        var reused = AMarkerOfThisRun() with
        {
            ProcessStartedAt = AMarkerOfThisRun().ProcessStartedAt.AddDays(-1),
        };

        Assert.That(reused.IsStillRunning(), Is.False);
    }

    [Test]
    public void IsStillRunning_OfAProcessThatIsNoLongerThere_IsFalse()
    {
        // Higher than any process id either Windows or Linux gives out, so nothing here depends on which
        // process happens to be running on the machine the tests are on.
        var gone = AMarkerOfThisRun() with { ProcessId = int.MaxValue };

        Assert.That(gone.IsStillRunning(), Is.False);
    }

    private static RunMarker AMarkerOfThisRun() => RunMarker.OfThisRun(
        new CrashedRun(WhatTheRunHadLoaded)
        {
            Machine = TheMachine,
            LastGoodSave = "saves/harvest.esav",
        },
        logFile: "runs/2026-12-24/log.jsonl");

    private static byte[] Rendered(RunMarker marker)
    {
        using var rendered = new MemoryStream();
        marker.RenderTo(rendered);
        return rendered.ToArray();
    }
}
