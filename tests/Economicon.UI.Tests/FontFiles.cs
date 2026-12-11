// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// The font files a test hands to a <see cref="FontLibrary"/>, and the reader that reads them. A file says
/// which face it reads into, so one library can hold a face that works beside one that cannot rasterize, and
/// <see cref="Damaged"/> is a file the reader refuses the way a rasterizer refuses a damaged font. With
/// <see cref="Hold"/> a read takes as long as the test needs it to, which is how a test sees what a frame does
/// while a font is still loading.
/// </summary>
internal sealed class FontFiles
{
    /// <summary>What the reader throws on a damaged file, so a test can tell it apart.</summary>
    public const string Refusal = "These bytes are not a font this reader can read.";

    /// <summary>A file the reader refuses.</summary>
    public static readonly ReadOnlyMemory<byte> Damaged = new("junk"u8.ToArray());

    private const byte Magic = (byte)'F';

    private static readonly TimeSpan GivingUp = TimeSpan.FromSeconds(10);

    // An object and not a Lock, because a held read waits inside it for the test to release it, which is
    // Monitor's to do (as WatchedFontFace holds a glyph the same way).
    private readonly object _gate = new();
    private readonly List<IFontFace> _faces = [];
    private int _reads;
    private bool _holding;
    private bool _held;

    /// <summary>How many files the reader has read, the ones it refused counted in.</summary>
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

    /// <summary>A font file that reads into <paramref name="face"/>, and into no other.</summary>
    public ReadOnlyMemory<byte> Of(IFontFace face)
    {
        lock (_gate)
        {
            _faces.Add(face);
            return new byte[] { Magic, (byte)(_faces.Count - 1) };
        }
    }

    /// <summary>A font file that reads into a <see cref="BoxFontFace"/> of its own.</summary>
    public ReadOnlyMemory<byte> OfABoxFont() => Of(new BoxFontFace());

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
            if (file.Length != 2 || file.Span[0] != Magic)
            {
                throw new InvalidOperationException(Refusal);
            }

            return _faces[file.Span[1]];
        }
    }
}
