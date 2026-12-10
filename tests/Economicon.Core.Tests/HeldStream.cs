// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests;

/// <summary>
/// A stream whose writes do not return until the test releases it: a disk that has stopped answering. What is
/// written reaches the memory behind it only after the release.
/// </summary>
internal sealed class HeldStream : MemoryStream
{
    private readonly ManualResetEventSlim _insideAWrite = new();
    private readonly ManualResetEventSlim _released = new();

    /// <summary>The thread that made the latest write.</summary>
    public Thread? WrittenBy { get; private set; }

    public void WaitUntilAWriteIsHeld() => _insideAWrite.Wait();

    public void Release() => _released.Set();

    /// <summary>Holds the writes from now on again, after a release.</summary>
    public void Hold() => _released.Reset();

    public override void Write(byte[] buffer, int offset, int count)
    {
        WrittenBy = Thread.CurrentThread;
        _insideAWrite.Set();
        _released.Wait();
        base.Write(buffer, offset, count);
    }

    protected override void Dispose(bool disposing)
    {
        _insideAWrite.Dispose();
        _released.Dispose();
        base.Dispose(disposing);
    }
}
