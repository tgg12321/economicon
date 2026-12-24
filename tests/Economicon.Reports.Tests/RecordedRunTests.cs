// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// A run that was recording its commands when it crashed. The report holds its command log, and the commands
/// in that copy played into a fresh world reach the same error: the crash can be looked at again rather than
/// only read about (goal.md, "Reproducible where it can be").
/// </summary>
public class RecordedRunTests
{
    /// <summary>What is taken at the till, the last of them the amount the till will not take.</summary>
    private static readonly long[] Takings = [7, 11, 13, TakingAction.JammingAmount];

    private string _reports = string.Empty;

    // Left open for the whole test on purpose: a run that died mid-tick was still holding its command log,
    // and a report has to copy a file somebody else has open.
    private readonly List<IDisposable> _theRunStillHeld = [];

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-recorded-run-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder()
    {
        foreach (var held in _theRunStillHeld)
        {
            held.Dispose();
        }

        _theRunStillHeld.Clear();
        Directory.Delete(_reports, recursive: true);
    }

    [Test]
    public void Write_ForARunThatWasRecording_HoldsACommandLogThatPlaysBackToTheSameError()
    {
        using var worlds = new AWorldToRecord();
        var recorded = Path.Combine(_reports, "commands-being-written.ecmd");
        var crashed = TheErrorOfTheRecordedRun(worlds, recorded, out var flush);

        var written = new CrashReport(_reports, TimeProvider.System, () => Takings.Length - 1, recentLog: null, ReportTimeLimit.Default)
            .Write(
                new CrashedRun(new CrashFacts()) { CommandLog = new CommandLogBeingWritten(recorded, flush) },
                "simulation",
                crashed);

        var copied = Path.Combine(written, CrashReport.CommandLogFileName);
        var replayed = Assert.Throws<InvalidOperationException>(
            () => ReplayInto(worlds, File.ReadAllBytes(copied)));
        Assert.Multiple(() =>
        {
            Assert.That(crashed.Message, Is.EqualTo(TakingAction.Jammed));
            Assert.That(replayed!.Message, Is.EqualTo(crashed.Message));
        });
    }

    // The run: every taking is submitted at the tick the world is on, recorded, and applied by the tick that
    // follows, the way a recording session records what it applies. The writer is left unflushed, as a run
    // that died mid-tick leaves it: getting the last command into the file is the report's own doing.
    private InvalidOperationException TheErrorOfTheRecordedRun(
        AWorldToRecord worlds, string path, out Action flush)
    {
        var world = worlds.Build();
        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite);
        var commands = new CommandLogWriter(
            file,
            [TillModule.TakeId],
            AWorldToRecord.CommandPayloadByteLimit,
            CommandLogWriter.DefaultBufferByteCapacity);
        _theRunStillHeld.Add(commands);
        _theRunStillHeld.Add(file);

        // The report's own flush, which is what a game hands the guard: it puts what is buffered in the file
        // and leaves the file where it is, because the run may still be writing to it.
        flush = () =>
        {
            commands.Flush();
            file.Flush();
        };

        return Assert.Throws<InvalidOperationException>(() => RunUntilTheTillJams(world, commands))!;
    }

    private static void RunUntilTheTillJams(World world, CommandLogWriter commands)
    {
        for (var taking = 0; taking < Takings.Length; taking++)
        {
            var payload = new ByteWriter(limit: AWorldToRecord.CommandPayloadByteLimit);
            TillPosting.Write(payload, new TillPosting(Takings[taking]));
            var command = new Command(
                TillModule.TakeId, playerSlot: 0, world.Tick, sequence: taking, payload.Written);
            world.Submit(command);
            commands.Record(command);
            world.Advance();
        }
    }

    private static void ReplayInto(AWorldToRecord worlds, byte[] log)
    {
        var world = worlds.Build();
        var reader = new CommandLogReader(log);
        while (reader.TryReadNext(out var command))
        {
            while (world.Tick < command.TargetTick)
            {
                world.Advance();
            }

            world.Submit(command);
            world.Advance();
        }
    }
}
