// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The thread <c>econ</c> hands the engine for its saves: it writes what the world's thread asks for, off
/// that thread, the bytes read back as the world they were taken from, and what each save cost this thread.
/// </summary>
public class SnapshotWriteThreadTests
{
    /// <summary>The smallest chunk a snapshot may be written at, so a small world is many chunks.</summary>
    private const int ChunkBytes = 64;

    private const int MaxChunkBytes = 1 << 20;
    private const int MaxUncompressedBytes = 1 << 20;
    private const int FewTicks = 3;

    [Test]
    public void TrySave_OnTheThreadEconHandsIn_WritesTheSaveOffTheWorldsOwnThread()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 4);
        using var metrics = new MetricSampler(capacity: 4);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var world = DiagWorld.Of(TimeProvider.System, profiler, metrics, log);
        Advance(world, FewTicks);
        using var written = new SaveStreamOfTheirs();
        var saves = new SnapshotWriteThread(
            world, pooledCopyCount: 1, ChunkBytes, TimeProvider.System, savesRecorded: 1);

        var asked = saves.Writer.TrySave(written);

        // Disposing is how a host waits for the saves it has asked for: the thread writes them, then ends.
        saves.Dispose();
        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.True, "the save was taken");
            Assert.That(saves.Failure, Is.Null, "what the save threw");
            Assert.That(saves.Writer.SavesWritten, Is.EqualTo(1), "saves written");
            Assert.That(
                written.WritingThreadId,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "not the thread the world ticks on");
            Assert.That(
                SavedWorld.ReadFrom(new MemoryStream(written.Bytes), MaxChunkBytes, MaxUncompressedBytes).Tick,
                Is.EqualTo(FewTicks),
                "the tick the save was taken at");
            Assert.That(saves.Writer.Progress.TotalBytes, Is.GreaterThan(0), "the save's own byte count");
            Assert.That(
                saves.Writer.Progress.DoneBytes,
                Is.EqualTo(saves.Writer.Progress.TotalBytes),
                "every byte of the finished save done");
        });
    }

    [Test]
    public void GetSave_AfterOneSaveIsWritten_SaysWhatTheWritingAloneCostThisThread()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 4);
        using var metrics = new MetricSampler(capacity: 4);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var world = DiagWorld.Of(TimeProvider.System, profiler, metrics, log);
        Advance(world, FewTicks);
        using var written = new SaveStreamOfTheirs();
        var saves = new SnapshotWriteThread(
            world, pooledCopyCount: 1, ChunkBytes, TimeProvider.System, savesRecorded: 1);

        saves.Writer.TrySave(written);

        saves.Dispose();
        Assert.That(saves.SavesRecorded, Is.EqualTo(1), "saves whose cost was kept");
        var cost = saves.GetSave(0);
        Assert.Multiple(() =>
        {
            Assert.That(cost.Timestamps, Is.GreaterThan(0), "what the writing took");
            Assert.That(cost.AllocatedBytes, Is.GreaterThanOrEqualTo(0), "what the writing allocated");
        });
    }

    [Test]
    public void GetSave_WithRoomForNoSave_SaysThereIsNoSuchSaveEvenAfterOneIsWritten()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 4);
        using var metrics = new MetricSampler(capacity: 4);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var world = DiagWorld.Of(TimeProvider.System, profiler, metrics, log);
        Advance(world, FewTicks);
        using var written = new SaveStreamOfTheirs();
        var saves = new SnapshotWriteThread(
            world, pooledCopyCount: 1, ChunkBytes, TimeProvider.System, savesRecorded: 0);

        saves.Writer.TrySave(written);

        saves.Dispose();
        Assert.Multiple(() =>
        {
            Assert.That(saves.Writer.SavesWritten, Is.EqualTo(1), "the save was still written");
            Assert.That(saves.SavesRecorded, Is.Zero, "saves whose cost was kept");
            Assert.Throws<ArgumentOutOfRangeException>(() => saves.GetSave(0));
        });
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    // Keeps the bytes and the thread that wrote them, which a MemoryStream cannot say.
    private sealed class SaveStreamOfTheirs : Stream
    {
        private readonly MemoryStream _bytes = new();

        internal int WritingThreadId { get; private set; }

        internal byte[] Bytes => _bytes.ToArray();

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => _bytes.Length;

        public override long Position
        {
            get => _bytes.Position;
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            WritingThreadId = Environment.CurrentManagedThreadId;
            _bytes.Write(buffer);
        }

        public override void Flush() => _bytes.Flush();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _bytes.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
