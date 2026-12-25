// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// The save a moment report carries, read back. It is an ordinary save of the world the moment was taken
/// from, written through the engine's own persistence path, so a reader with the same modules puts the state
/// behind the picture back as it stood and plays on from it (goal.md, "Each completed report contains the
/// evidence for its moment").
/// </summary>
public class RestoredMomentTests
{
    /// <summary>What is taken at the till before the moment is reported, and what is taken after it.</summary>
    private static readonly long[] BeforeTheMoment = [7, 11, 13];

    private static readonly long[] AfterTheMoment = [17, 19, 23];

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-restored-moment-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// The save in a report is the source session's own state at the tick it was copied at: restored into a
    /// world of the same modules it stands at that tick with that state, and the two played on under the
    /// same commands stay the same world. This is what makes a report a moment somebody else can carry on
    /// from, and not only a picture of one.
    /// </summary>
    [Test]
    public void TheSave_RestoredIntoAWorldOfTheSameModules_IsTheSourceStateAndPlaysOnWithIt()
    {
        using var worlds = new AWorldToRun();
        var source = worlds.Build();
        Take(source, BeforeTheMoment);
        var atTheMoment = source.StateHashNow();

        var save = MomentReport.Begun(_reports, TimeProvider.System).TheSaveWritten(TheWorldCopiedFrom(source));

        var restored = worlds.Build();
        Restore(restored);
        var putBackAtTick = restored.Tick;
        var putBack = restored.StateHashNow();

        Take(source, AfterTheMoment);
        Take(restored, AfterTheMoment);
        Assert.Multiple(() =>
        {
            Assert.That(save.NotWritten, Is.Null, "the save was written");
            Assert.That(putBackAtTick, Is.EqualTo(save.Tick), "it stands at the tick the save was taken at");
            Assert.That(putBack, Is.EqualTo(atTheMoment), "with the state the source had at that tick");
            Assert.That(
                restored.StateHashNow(),
                Is.EqualTo(source.StateHashNow()),
                "and the same commands take both to the same state");
        });
    }

    // The world as the simulation hands it to a report: the copy is taken at a tick boundary and the writing
    // of it is nobody's tick, which is why the snapshot is taken here and the save written by the delegate.
    private static StateOfTheMoment TheWorldCopiedFrom(World world)
    {
        var snapshot = WorldSnapshot.Of(world);
        var contents = new SaveContents
        {
            Snapshot = snapshot,
            Modules = SavedModule.AllOf(world),
            Stores = SavedStoreVersion.AllOf(world),
        };

        return new StateOfTheMoment(world.Tick, to => SaveWriter.Write(to, contents), NotCopied: null);
    }

    // The save read back out of the bundle on disk and put into a world, as a reader of a report does it.
    private void Restore(World into)
    {
        using var file = File.OpenRead(Path.Combine(TheOneReportWritten(), MomentReport.SaveFileName));
        var load = new SaveLoad(file, into, new SaveReadLimits());
        Assert.That(load.ReadTheSave(), Is.Null, "nothing the save needs is missing");
        load.RestoreTheWorld();
    }

    private string TheOneReportWritten() => Directory.GetDirectories(_reports).Single();

    // Every taking submitted at the tick the world is on and applied by the tick that follows, as a session
    // that plays what it is given applies it.
    private static void Take(World world, long[] amounts)
    {
        foreach (var amount in amounts)
        {
            var payload = new ByteWriter(limit: AWorldToRun.CommandPayloadByteLimit);
            TillPosting.Write(payload, new TillPosting(amount));
            world.Submit(new Command(
                TillModule.TakeId, playerSlot: 0, world.Tick, sequence: amount, payload.Written));
            world.Advance();
        }
    }
}
