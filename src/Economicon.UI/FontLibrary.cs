// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.UI;

/// <summary>
/// The fonts the engine knows, each under its own <c>pack:name</c> ID, and the dense number its glyphs are
/// asked for by. Registering a font hands over its file and costs almost nothing; reading that file into a
/// face is heavy one-off work and runs on a thread of the caller's (design section 4.2), so a frame drawn
/// while a font is still loading counts its glyphs as pending and draws them in a later frame.
/// </summary>
/// <remarks>
/// <para>
/// A font's number is this library's and means nothing outside the run that gave it out, so whatever is
/// written down - a log line, a save, CLI output - carries the ID and not the number.
/// </para>
/// <para>
/// <see cref="Register"/> is the caller's setup thread's and <see cref="Load"/> a thread of its own's; one
/// thread at a time loads. <see cref="TryFace"/>, <see cref="Count"/> and <see cref="Registered"/> are for
/// the frame thread and allocate nothing, and each reads what the loading has published so far: a font the
/// loading finished a moment ago may still read as loading, and the frame after that has it.
/// </para>
/// </remarks>
public sealed partial class FontLibrary
{
    private readonly FontFileReader _read;
    private readonly int _largestFontBytes;
    private readonly JsonLinesLogger _logger;
    private readonly Dictionary<NamespacedId, int> _numbers = [];
    private readonly Lock _registering = new();

    // One entry per font, in the order they were registered, so an entry's place in it is the font's number.
    // Registering replaces the whole array, and no entry ever moves or is dropped, so a frame thread reading
    // one is reading a font that is still there.
    private Font[] _fonts = [];
    private int _loading;

    /// <summary>Takes the reader every font's file goes through and the largest file one may be.</summary>
    /// <param name="read">What reads a font file's bytes into a face.</param>
    /// <param name="largestFontBytes">
    /// The most bytes one font's file may hold. It is the caller's number, so a game that ships a font larger
    /// than the engine's own ever is raises it without a rewrite; the measurements behind the engine's
    /// recommended 64 MiB are in work/m4-text/progress.md (T6).
    /// </param>
    /// <param name="logger">Where each font read and each font refused is recorded.</param>
    /// <exception cref="ArgumentNullException"><paramref name="read"/> or <paramref name="logger"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="largestFontBytes"/> is not positive.</exception>
    public FontLibrary(FontFileReader read, int largestFontBytes, JsonLinesLogger logger)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(largestFontBytes);

        _read = read;
        _largestFontBytes = largestFontBytes;
        _logger = logger;
    }

    /// <summary>How many fonts are registered. Their numbers are 0 to one less than this.</summary>
    public int Count => Volatile.Read(ref _fonts).Length;

    /// <summary>
    /// Registers a font file under its ID and answers the number its glyphs are asked for by. The file is
    /// not read here: <see cref="Load"/> reads it, off the frame thread.
    /// </summary>
    /// <param name="id">The font's <c>pack:name</c>, which no other registered font may share.</param>
    /// <param name="file">The font file's bytes, which the library keeps until it has read them.</param>
    /// <exception cref="ArgumentException">
    /// The file holds no bytes or more than the limit, or another font is registered under
    /// <paramref name="id"/>.
    /// </exception>
    public int Register(NamespacedId id, ReadOnlyMemory<byte> file)
    {
        lock (_registering)
        {
            RefuseAFileThatIsNotWorthReading(id, file);
            var fonts = _fonts;
            var number = fonts.Length;

            // A copy rather than a list, so the frame thread reads an array that never grows under it.
            var grown = new Font[number + 1];
            fonts.CopyTo(grown, 0);
            grown[number] = new Font(id, file);
            _numbers.Add(id, number);
            Volatile.Write(ref _fonts, grown);
            return number;
        }
    }

    /// <summary>
    /// The face of a font the loading has read, for the frame thread. False where it has not read the font
    /// yet or cannot read it at all, which is when the font's glyphs count as pending. Allocates nothing.
    /// </summary>
    /// <param name="font">The number <see cref="Register"/> gave the font.</param>
    /// <param name="face">The face, or null where there is none to draw with yet.</param>
    /// <exception cref="ArgumentOutOfRangeException">No font is registered under that number.</exception>
    public bool TryFace(int font, [NotNullWhen(true)] out IFontFace? face)
    {
        face = Volatile.Read(ref FontNumbered(font).Face);
        return face is not null;
    }

    /// <summary>What the library can say about one font, for the frame thread. Allocates nothing.</summary>
    /// <param name="font">The number <see cref="Register"/> gave the font.</param>
    /// <exception cref="ArgumentOutOfRangeException">No font is registered under that number.</exception>
    public RegisteredFont Registered(int font)
    {
        var entry = FontNumbered(font);
        var state = Volatile.Read(ref entry.Face) is not null
            ? FontState.Ready
            : Volatile.Read(ref entry.Unreadable) ? FontState.Unreadable : FontState.Loading;
        return new RegisteredFont(entry.Id, state, Volatile.Read(ref entry.MicrosecondsToLoad));
    }

    /// <summary>
    /// Reads every registered font the library has not read yet, on the thread that calls it, and answers how
    /// many it read. A file the reader rejects is not a failure of the engine's: the font is left unreadable
    /// with its error in the log, and the fonts behind it are read all the same.
    /// </summary>
    /// <exception cref="InvalidOperationException">Another thread is reading fonts for this library.</exception>
    public int Load()
    {
        if (Interlocked.Exchange(ref _loading, 1) != 0)
        {
            throw new InvalidOperationException("One thread at a time reads a library's fonts.");
        }

        try
        {
            return ReadWhatIsNotReadYet();
        }
        finally
        {
            Volatile.Write(ref _loading, 0);
        }
    }

    private int ReadWhatIsNotReadYet()
    {
        var read = 0;
        foreach (var font in Volatile.Read(ref _fonts))
        {
            if (font.Face is not null || font.Unreadable)
            {
                continue;
            }

            if (ReadOne(font))
            {
                read++;
            }
        }

        return read;
    }

    private bool ReadOne(Font font)
    {
        var started = Stopwatch.GetTimestamp();
        IFontFace face;
        try
        {
            face = _read(font.File);
        }
        catch (Exception refused)
        {
            // A font file is untrusted input and the rasterizer behind this reader is a port of C code that
            // throws whatever its own reads throw (work/m4-text/progress.md, T1: Exception from one port,
            // IndexOutOfRangeException from the other). Nothing here can list those types, and a font the
            // engine cannot read must never close the game, so every one of them is reported the same way.
            font.File = ReadOnlyMemory<byte>.Empty;
            Volatile.Write(ref font.Unreadable, true);
            FontRefused(_logger, font.Id.ToString(), refused.GetType().Name, refused.Message);
            return false;
        }

        var microseconds = MicrosecondsSince(started);
        font.File = ReadOnlyMemory<byte>.Empty;
        Volatile.Write(ref font.MicrosecondsToLoad, microseconds);

        // The face last, so a frame that sees one sees the time beside it.
        Volatile.Write(ref font.Face, face);
        FontRead(_logger, font.Id.ToString(), microseconds);
        return true;
    }

    private static long MicrosecondsSince(long started) =>
        (Stopwatch.GetTimestamp() - started) * 1_000_000 / Stopwatch.Frequency;

    private Font FontNumbered(int font)
    {
        var fonts = Volatile.Read(ref _fonts);
        if ((uint)font >= (uint)fonts.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(font),
                font,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "No font is registered under number {0}: the library holds {1}.",
                    font,
                    fonts.Length));
        }

        return fonts[font];
    }

    private void RefuseAFileThatIsNotWorthReading(NamespacedId id, ReadOnlyMemory<byte> file)
    {
        if (file.IsEmpty)
        {
            throw new ArgumentException(
                $"Font '{id}' was given a file with no bytes in it.", nameof(file));
        }

        if (file.Length > _largestFontBytes)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Font '{0}' was given a file of {1} bytes, and a font file holds at most {2}.",
                    id,
                    file.Length,
                    _largestFontBytes),
                nameof(file));
        }

        if (_numbers.ContainsKey(id))
        {
            throw new ArgumentException(
                $"A font is registered under '{id}' already: one ID names one font.", nameof(id));
        }
    }

    [LogMessage(LogLevel.Information, "Read font {Font} in {Microseconds} us")]
    private static partial void FontRead(JsonLinesLogger logger, string font, long microseconds);

    [LogMessage(LogLevel.Error, "Font {Font} cannot be read: {Refusal} ({Reason})")]
    private static partial void FontRefused(
        JsonLinesLogger logger, string font, string refusal, string reason);

    // One font's file and what reading it came to. A class, so the array the frame thread reads never has to
    // be copied again to record that a font is now there.
    private sealed class Font(NamespacedId id, ReadOnlyMemory<byte> file)
    {
        public IFontFace? Face;
        public bool Unreadable;
        public long MicrosecondsToLoad;

        // Dropped as soon as the font is read or refused: a font file is the largest thing text holds, and
        // holding 36 MB of it for the rest of the run buys nothing.
        public ReadOnlyMemory<byte> File = file;

        public NamespacedId Id => id;
    }
}
