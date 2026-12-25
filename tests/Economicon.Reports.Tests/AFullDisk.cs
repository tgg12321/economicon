// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports.Tests;

/// <summary>
/// A file on a disk with nothing left on it: the file is made, as a real disk makes it, and then every write
/// to it is refused - which is what a report has to survive without taking the error it was written for down
/// with it, and what leaves half a file behind if nothing takes it away again (goal.md). No real file system
/// can be made to do this on every system the engine builds for, so the report is handed these instead.
/// </summary>
/// <param name="file">The real file it stands in for, which it makes and closes but never writes to.</param>
internal sealed class AFullDisk(Stream file) : Stream
{
    /// <summary>What the system says when a write will not fit, so a report can quote it.</summary>
    internal const string NoSpaceLeft = "There is not enough space on the disk.";

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new IOException(NoSpaceLeft);

    public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException(NoSpaceLeft);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            file.Dispose();
        }

        base.Dispose(disposing);
    }
}
