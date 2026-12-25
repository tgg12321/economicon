// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// A file of a report written without the private text in it: the log beside the manifest and the copy of the
/// commands pass through one of these, because neither is the report's own text and both may hold a path, a
/// name or a secret the run had logged (<see cref="PrivateText"/>).
/// </summary>
/// <remarks>
/// What is written arrives in pieces - a ring hands over its two halves, a copy hands over a buffer at a time
/// - and a piece may end in the middle of something to replace, so the bytes that may be the start of one are
/// held back until the bytes after them decide. Closing the file is what says nothing more follows, so a
/// caller must dispose this and not the file underneath it.
/// </remarks>
/// <param name="to">The file in the report, which this closes with itself.</param>
/// <param name="privateText">What must not reach that file.</param>
internal sealed class WithoutPrivateText(Stream to, PrivateText privateText) : Stream
{
    private byte[] _undecided = [];
    private byte[] _scan = [];
    private int _undecidedCount;
    private bool _closed;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    // Not the held bytes: they are held because what follows them decides whether they are part of something
    // to replace, and nothing but the close of the file says that nothing follows.
    public override void Flush() => to.Flush();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        var total = _undecidedCount + buffer.Length;
        if (_scan.Length < total)
        {
            Array.Resize(ref _scan, total);
        }

        _undecided.AsSpan(0, _undecidedCount).CopyTo(_scan);
        buffer.CopyTo(_scan.AsSpan(_undecidedCount));
        var undecided = privateText.ReplacedInto(_scan.AsSpan(0, total), to, nothingFollows: false);
        Hold(_scan.AsSpan(total - undecided, undecided));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_closed)
        {
            _closed = true;
            try
            {
                // Nothing follows now, so what was held is written as it stands: a file that ends in the
                // first bytes of a path was never holding that path.
                privateText.ReplacedInto(_undecided.AsSpan(0, _undecidedCount), to, nothingFollows: true);
            }
            finally
            {
                to.Dispose();
            }
        }

        base.Dispose(disposing);
    }

    private void Hold(ReadOnlySpan<byte> bytes)
    {
        if (_undecided.Length < bytes.Length)
        {
            Array.Resize(ref _undecided, bytes.Length);
        }

        bytes.CopyTo(_undecided);
        _undecidedCount = bytes.Length;
    }
}
