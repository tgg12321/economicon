// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using Economicon.Render;
using Economicon.Reports;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// The host's part of the crash guard: a failure on the simulation thread breaks the world before the frame
/// can save it again, and reaches the frame marked as the simulation's own, so the report a guard writes
/// there names the thread it came from. The whole way through to a report and an exit code is in
/// <c>Economicon.Quality.Tests.SampleSceneCrashTests</c>, which crashes a real hosted game.
/// </summary>
public partial class GameHostTests
{
    /// <summary>
    /// The way back after a crash is the save from before it: a world that has broken keeps running long
    /// enough for the frame to save it, and that save is of the broken state (goal.md).
    /// </summary>
    [Test]
    public void StartSimulation_WithAGuardAndAWorldThatBreaks_KeepsTheSaveFromBeforeItAsTheWayBack()
    {
        var reports = Directory.CreateTempSubdirectory("economicon-host-crash-").FullName;
        try
        {
            using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
            using var metrics = new MetricSampler(8);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim(true);
            using var host = new GameHost(
                log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
            using var guard = CrashGuard.Install(reports, TimeProvider.System, () => host.Tick);
            var probe = new Probe(entered, release) { Failure = new ArithmeticException() };
            guard.SaveWritten("saves/before-the-world-broke.esav");
            host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), guard: guard);
            Assert.That(entered.Wait(60_000), Is.True);
            Assert.That(probe.Driver!.Join(60_000), Is.True);

            guard.SaveWritten("saves/the-world-as-it-broke.esav");

            Assert.That(guard.LastGoodSave, Is.EqualTo("saves/before-the-world-broke.esav"));

            // A host that goes with a fault nobody looked at throws it from Dispose, which here is the
            // frame's own way of finding it; the guard has already been told, which is what this is about.
            Assert.Throws<InvalidOperationException>(() => host.NextFrame(default));
            host.Dispose();
        }
        finally
        {
            Directory.Delete(reports, recursive: true);
        }
    }

    /// <summary>
    /// The frame is where a failure of the simulation's reaches a thread's top, so without the mark a report
    /// written there would name the frame thread and the simulation would look well.
    /// </summary>
    [Test]
    public void NextFrame_AfterTheWorldBroke_FailsWithAnErrorMarkedAsComingFromTheSimulation()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(
            log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release) { Failure = new ArithmeticException() };
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe));
        Assert.That(entered.Wait(60_000), Is.True);
        Assert.That(probe.Driver!.Join(60_000), Is.True);

        var error = Assert.Throws<InvalidOperationException>(() => host.NextFrame(default));

        Assert.That(ThreadAFailureCameFrom.Of(error!), Is.EqualTo(EngineThread.Simulation));
        host.Dispose();
    }

    /// <summary>
    /// A guard costs two event handlers for the life of the process and nothing at all per frame, so a game
    /// that installs one draws at the same cost as one that does not (goal.md's budget).
    /// </summary>
    [Test]
    public void NextFrame_FrameAfterFrameWithAGuardInstalled_AllocatesNothing()
    {
        var reports = Directory.CreateTempSubdirectory("economicon-host-guarded-").FullName;
        try
        {
            using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
            using var host = new GameHost(
                log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
            using var guard = CrashGuard.Install(reports, TimeProvider.System, () => host.Tick);
            host.OpenView(new NamespacedId("test:drawing-nothing"), _ => { });

            Assert.That(Allocation.Measure(10, 64, _ => host.NextFrame(default)), Is.Zero);
        }
        finally
        {
            Directory.Delete(reports, recursive: true);
        }
    }

    [Test]
    public void TheRunBefore_WhereNoRunBeforeThisOneWentWrong_IsARunThatEndedWell()
    {
        Assert.That(HowTheLastRunEnded.TheRunBefore([]), Is.EqualTo(HowTheLastRunEnded.Well));
    }

    [Test]
    public void TheRunBefore_OfARunThatDidNotEnd_IsThatRunsReportAndTheSaveItCanGoBackTo()
    {
        ImmutableArray<RunThatDidNotEnd> runs =
            [new RunThatDidNotEnd("reports/crash-20261224-180407-d0a799", "saves/harvest.esav")];

        var last = HowTheLastRunEnded.TheRunBefore(runs);

        Assert.Multiple(() =>
        {
            Assert.That(last.Badly, Is.True);
            Assert.That(last.Report, Is.EqualTo("reports/crash-20261224-180407-d0a799"));
            Assert.That(last.LastGoodSave, Is.EqualTo("saves/harvest.esav"));
        });
    }

    /// <summary>
    /// A PC cut off with two games running leaves two runs for the next start, and the one the player was
    /// last in is the newer of them: a report folder is named for the time it was written.
    /// </summary>
    [Test]
    public void TheRunBefore_OfSeveralRunsThatDidNotEnd_IsTheNewestOfThem()
    {
        ImmutableArray<RunThatDidNotEnd> runs =
        [
            new RunThatDidNotEnd("reports/crash-20261224-180407-d0a799", "saves/harvest.esav"),
            new RunThatDidNotEnd("reports/crash-20261201-093000-0a1b2c", "saves/midwinter.esav"),
        ];

        var last = HowTheLastRunEnded.TheRunBefore(runs);

        Assert.That(last.Report, Is.EqualTo("reports/crash-20261224-180407-d0a799"));
    }
}
