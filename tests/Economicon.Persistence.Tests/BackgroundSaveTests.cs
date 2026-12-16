// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Saves written on the thread the host hands in (work/m2-snapshots/goal.md, "The background worker"): the
/// copy is taken on the sim thread at a tick boundary, and compressing and writing it happen on the host's
/// own thread while the world goes on ticking.
/// </summary>
public class BackgroundSaveTests
{
    /// <summary>The smallest chunk a snapshot may be written at, so a small world is many chunks.</summary>
    private const int ChunkBytes = 64;

    /// <summary>What a reader of these saves allows, far above anything a test world comes to.</summary>
    private const int MaxChunkBytes = 1 << 20;
    private const int MaxUncompressedBytes = 1 << 20;

    private const int FewTicks = 4;

    /// <summary>What the job pool names its worker threads, which a save must not be written on.</summary>
    private const string TickWorkerThreadName = "Economicon job worker";

    /// <summary>The ticks the world runs while a save of an earlier tick is still being written.</summary>
    private const int TicksWhileASaveIsWritten = 10;

    /// <summary>How long a save of a test's world must not be written in for nothing to have driven it.</summary>
    private static readonly TimeSpan ShortEnoughThatNothingRanIt = TimeSpan.FromMilliseconds(250);

    [Test]
    public void TrySave_WithAThreadTheHostHandedIn_WritesTheSaveOnThatThreadAndNotTheSimThread()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        using var save = new SaveStream();
        using var writer = new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes);
        using var saving = new SavingThread(writer);

        var asked = writer.TrySave(save);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.True, "the save was taken");
            Assert.That(saving.WaitUntilItHasWritten(saves: 1), Is.True, $"one save written ({saving.Failure})");
            Assert.That(save.WritingThreadId, Is.EqualTo(saving.ThreadId), "the thread that wrote the bytes");
            Assert.That(
                save.WritingThreadId,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "not the thread the world ticks on");
            Assert.That(
                save.WritingThreadName,
                Does.Not.StartWith(TickWorkerThreadName),
                "not one of the pool's tick workers");
            Assert.That(save.Bytes, Is.Not.Empty, "the bytes written");
        });
    }

    // Economicon.Persistence starts no thread of its own: with no host thread calling WriteOneSave, a save
    // the sim thread asked for sits in its pooled copy and nothing writes it. The bug this catches is a
    // writer that starts a thread (or hands the work to the thread pool) behind the host's back.
    [Test]
    public void TrySave_WithNothingDrivingTheWriter_WritesNothingOfItsOwnAccord()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        using var save = new SaveStream();
        using var writer = new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes);

        Assert.That(writer.TrySave(save), Is.True);

        Assert.Multiple(() =>
        {
            Assert.That(save.WaitUntilItIsWritten(ShortEnoughThatNothingRanIt), Is.False, "nothing wrote it");
            Assert.That(writer.SavesWritten, Is.Zero, "saves written");
        });
    }

    [Test]
    public void Progress_ReadWhileASaveIsWritten_RisesToTheSavesOwnBytesAndChunks()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        using var save = new SaveStream();
        using var writer = new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes);
        var seen = new List<SaveProgress>();
        save.AtEachWrite = () => seen.Add(writer.Progress);
        using var saving = new SavingThread(writer);

        writer.TrySave(save);
        Assert.That(saving.WaitUntilItHasWritten(saves: 1), Is.True, $"one save written ({saving.Failure})");

        var read = SavedWorld.ReadFrom(new MemoryStream(save.Bytes), MaxChunkBytes, MaxUncompressedBytes);
        Assert.Multiple(() =>
        {
            Assert.That(seen, Has.Count.GreaterThan(2), "progress readings while the save was written");
            Assert.That(seen.Select(progress => progress.DoneBytes), Is.Ordered, "the bytes done only rise");
            Assert.That(seen[0].DoneBytes, Is.Zero, "nothing done at the first write");
            Assert.That(seen[^1].DoneBytes, Is.GreaterThan(0), "something done at the last write");
            Assert.That(seen.Select(progress => progress.DoneChunks), Is.Ordered, "the chunks done only rise");
            Assert.That(
                writer.Progress,
                Is.EqualTo(new SaveProgress(
                    read.Summary().UncompressedByteCount,
                    read.Summary().UncompressedByteCount,
                    read.Summary().ChunkCount,
                    read.Summary().ChunkCount)),
                "the finished save's progress is its own uncompressed bytes and chunks, done in full");
        });
    }

    [Test]
    public void Advance_WhileASaveIsStillBeingWritten_WritesTheWorldOfTheSavesOwnTick()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        var hashWhenSaved = WorldLook.StateHashOf(world);
        using var save = new SaveStream();
        save.HoldTheWriterAfter(bytes: 0);
        using var writer = new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes);
        using var saving = new SavingThread(writer);

        writer.TrySave(save);
        Assert.That(save.WaitUntilItIsHeld(SavingThread.LongEnough), Is.True, "the save was held mid-write");
        Advance(world, TicksWhileASaveIsWritten);
        save.LetTheWriterGo();
        Assert.That(saving.WaitUntilItHasWritten(saves: 1), Is.True, $"one save written ({saving.Failure})");

        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());
        SavedWorld.ReadFrom(new MemoryStream(save.Bytes), MaxChunkBytes, MaxUncompressedBytes).RestoreInto(loaded);
        Assert.Multiple(() =>
        {
            Assert.That(loaded.Tick, Is.EqualTo(FewTicks), "the tick the save was taken at");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(hashWhenSaved), "the state of that tick");
            Assert.That(world.Tick, Is.EqualTo(FewTicks + TicksWhileASaveIsWritten), "the world went on ticking");
            Assert.That(
                WorldLook.StateHashOf(world), Is.Not.EqualTo(hashWhenSaved), "those ticks changed the world");
        });
    }

    // The pool is what makes a save of a world that is still ticking safe, and it is finite: with every
    // pooled copy still being written, the sim thread is told so and goes on with its tick rather than
    // waiting for a disk (work/m2-snapshots/questions.md, A4).
    [Test]
    public void TrySave_WhileEveryPooledCopyIsStillBeingWritten_IsRefusedAndCounted()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        using var held = new SaveStream();
        held.HoldTheWriterAfter(bytes: 0);
        using var second = new SaveStream();
        using var writer = new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes);
        using var saving = new SavingThread(writer);

        writer.TrySave(held);
        Assert.That(held.WaitUntilItIsHeld(SavingThread.LongEnough), Is.True, "the first save was held mid-write");
        var refused = writer.TrySave(second);
        held.LetTheWriterGo();

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.False, "the second save was refused");
            Assert.That(writer.SavesRefused, Is.EqualTo(1), "saves refused");
            Assert.That(saving.WaitUntilItHasWritten(saves: 1), Is.True, $"the first save ({saving.Failure})");
            Assert.That(second.Bytes, Is.Empty, "the refused save wrote nothing");
        });
    }

    // Two pooled copies take the save the one-copy writer above refuses, which is what a host that would
    // rather queue a save than lose it passes.
    [Test]
    public void TrySave_WhileOneOfTwoPooledCopiesIsStillBeingWritten_IsTakenAndWrittenAfterIt()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        using var held = new SaveStream();
        held.HoldTheWriterAfter(bytes: 0);
        using var second = new SaveStream();
        using var writer = new SnapshotWriter(world, pooledCopyCount: 2, ChunkBytes);
        using var saving = new SavingThread(writer);

        writer.TrySave(held);
        Assert.That(held.WaitUntilItIsHeld(SavingThread.LongEnough), Is.True, "the first save was held mid-write");
        Advance(world, TicksWhileASaveIsWritten);
        var taken = writer.TrySave(second);
        held.LetTheWriterGo();

        Assert.Multiple(() =>
        {
            Assert.That(taken, Is.True, "the second save was taken");
            Assert.That(writer.SavesRefused, Is.Zero, "saves refused");
            Assert.That(saving.WaitUntilItHasWritten(saves: 2), Is.True, $"both saves ({saving.Failure})");
            Assert.That(
                TickOf(second.Bytes),
                Is.EqualTo(FewTicks + TicksWhileASaveIsWritten),
                "the second save is of the tick it was taken at");
            Assert.That(TickOf(held.Bytes), Is.EqualTo(FewTicks), "the first save is of its own tick");
        });
    }

    private static long TickOf(byte[] bytes) =>
        SavedWorld.ReadFrom(new MemoryStream(bytes), MaxChunkBytes, MaxUncompressedBytes).Tick;

    private static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        Advance(world, ticks);
        return world;
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }
}
