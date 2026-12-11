// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// The font files a <see cref="BoxFontFace"/> is read from, and the reader that reads them. A file is four
/// magic bytes and nothing more, so a test can hand over one the reader takes, one it rejects the way a real
/// rasterizer rejects a damaged font, and - with <see cref="Hold"/> - one that takes as long as the test
/// needs it to.
/// </summary>
internal sealed class BoxFontReader
{
    /// <summary>A font file the reader reads into a face.</summary>
    public static readonly ReadOnlyMemory<byte> AFileItReads = new("BOXF"u8.ToArray());

    /// <summary>A font file the reader will not read, as a rasterizer refuses a damaged font.</summary>
    public static readonly ReadOnlyMemory<byte> AFileItRejects = new("junk"u8.ToArray());

    /// <summary>What the reader throws on <see cref="AFileItRejects"/>, so a test can tell it apart.</summary>
    public const string Refusal = "These bytes are not a box font.";

    private static readonly TimeSpan GivingUp = TimeSpan.FromSeconds(10);

    private readonly object _gate = new();
    private int _reads;
    private bool _holding;
    private bool _held;

    /// <summary>How many files the reader has read, rejections counted in.</summary>
    public int Reads
    {
        get
        {
            lock (_gate)
            {
                return _reads;
            }
        }
    }

    /// <summary>Holds every read from now on inside the reader until <see cref="Release"/>.</summary>
    public void Hold()
    {
        lock (_gate)
        {
            _holding = true;
        }
    }

    /// <summary>Waits until a file is being read and held inside the reader.</summary>
    public void WaitUntilHolding()
    {
        lock (_gate)
        {
            while (!_held)
            {
                if (!Monitor.Wait(_gate, GivingUp))
                {
                    throw new TimeoutException("No font was read while the reader was held.");
                }
            }
        }
    }

    public void Release()
    {
        lock (_gate)
        {
            _holding = false;
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>Reads one font file, as <see cref="FontFileReader"/> asks.</summary>
    public IFontFace Read(ReadOnlyMemory<byte> file)
    {
        lock (_gate)
        {
            _held = true;
            Monitor.PulseAll(_gate);
            while (_holding)
            {
                if (!Monitor.Wait(_gate, GivingUp))
                {
                    throw new TimeoutException("The reader was never released.");
                }
            }

            _reads++;
        }

        if (!file.Span.SequenceEqual(AFileItReads.Span))
        {
            throw new InvalidOperationException(Refusal);
        }

        return new BoxFontFace();
    }
}
