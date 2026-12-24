// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// A pack the engine loads content from: a folder (<see cref="FolderPack"/>) or a zip archive
/// (<see cref="ZipPack"/>). Both kinds answer the same two questions - which files the pack holds, and the
/// bytes of one of them - so that every later stage sees one thing (design section 7). The file list is
/// relative to the pack root with forward slashes and in ordinal order, so Windows, Linux and macOS see the
/// same pack, and nothing outside the pack is ever read (design section 8).
/// </summary>
public abstract class ContentPack : IDisposable
{
    // Reading a file in one piece would mean trusting the length it reports before a byte of it has arrived.
    private const int ChunkBytes = 64 * 1024;

    // Set once the pack is closed, so a read after that is a fault like any other rather than an exception
    // out of whatever the pack had open.
    private bool _closed;

    private protected ContentPack(string pack, ImmutableArray<string> files, ContentLimits limits)
    {
        Pack = pack;
        Files = files;
        Limits = limits;
    }

    /// <summary>The ID of this pack, named in every value and every fault that comes from it.</summary>
    public string Pack { get; private set; }

    /// <summary>
    /// Every file the pack holds, relative to the pack root with forward slashes, in ordinal order.
    /// </summary>
    public ImmutableArray<string> Files { get; }

    /// <summary>The limits this pack was opened with.</summary>
    public ContentLimits Limits { get; }

    /// <summary>Reads one file of the pack by its path in <see cref="Files"/>.</summary>
    public PackFileResult Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (RefusalOfThePath(path) is { } refusal)
        {
            return new PackFileResult(default, refusal);
        }

        // Loading a pack reports its faults as values (ContentException), and the file system can refuse a
        // file the pack lists: a hot reload reads a folder a person is editing, where an editor or a backup
        // tool may still hold the file it just wrote.
        try
        {
            return ReadWithinTheLimits(path);
        }
        catch (IOException cause)
        {
            return new PackFileResult(default, Unreadable(Pack, path, cause));
        }
        catch (UnauthorizedAccessException cause)
        {
            return new PackFileResult(default, Unreadable(Pack, path, cause));
        }
    }

    /// <summary>
    /// Opens one file of the pack by its path in <see cref="Files"/>, for a reader that takes it a block at
    /// a time rather than whole: a music track a voice decodes while it plays
    /// (work/engine-audio/progress.md, T5). The caller closes the stream.
    /// </summary>
    /// <remarks>
    /// A folder pack's file is opened where it lies, so however long the track is, only the reader's own
    /// buffer is held; <see cref="ContentLimits.MaxFileBytes"/> is not weighed, because it is there to bound
    /// the memory a whole file would take and a stream takes none of it. An archive's entry cannot be seeked
    /// where it lies, and a compressed format's decoder reads its file's end to learn the track's length, so
    /// an archive hands over the entry's bytes - read through every limit, exactly as <see cref="Read"/>
    /// does - and the samples, which are several times larger, are still never held whole.
    /// </remarks>
    public PackFileOpen OpenRead(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (RefusalOfThePath(path) is { } refusal)
        {
            return new PackFileOpen(null, refusal);
        }

        try
        {
            return OpenWithinTheLimits(path);
        }
        catch (IOException cause)
        {
            return new PackFileOpen(null, Unreadable(Pack, path, cause));
        }
        catch (UnauthorizedAccessException cause)
        {
            return new PackFileOpen(null, Unreadable(Pack, path, cause));
        }
    }

    /// <summary>Releases what the pack holds open. A folder pack holds nothing; an archive holds its file.</summary>
    public void Dispose()
    {
        _closed = true;
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Reads a file this pack is known to hold, stopping at the limits as the bytes arrive.</summary>
    protected abstract PackFileResult ReadWithinTheLimits(string path);

    /// <summary>Opens a file this pack is known to hold for reading, within the limits its kind can weigh.</summary>
    protected abstract PackFileOpen OpenWithinTheLimits(string path);

    /// <inheritdoc cref="Dispose()"/>
    /// <param name="disposing">Whether managed state is being released.</param>
    protected virtual void Dispose(bool disposing)
    {
    }

    // The faults every way into a file of a pack answers before it touches one, whichever kind the pack is.
    private ContentError? RefusalOfThePath(string path)
    {
        // A host may close its packs and run the code they carried afterwards (src/Economicon.Cli/ScenarioCode.cs
        // does), and that code may ask for a file at any time. A folder pack holds nothing open and would
        // read the file as if the pack were still there, an archive would throw out of its closed file: both
        // are the same mistake and both answer it here.
        if (_closed)
        {
            return Fault(
                Pack, path, ContentErrorKind.FileUnreadable, "this pack was closed before this file was read");
        }

        if (PackPath.Fault(path) is { } fault)
        {
            return Fault(Pack, path, ContentErrorKind.PathNotInsidePack, fault);
        }

        return ImmutableArray.BinarySearch(Files, path, StringComparer.Ordinal) < 0
            ? Fault(Pack, path, ContentErrorKind.FileNotInPack, "this pack has no file at that path")
            : null;
    }

    private static ContentError Unreadable(string pack, string path, Exception cause) =>
        Fault(pack, path, ContentErrorKind.FileUnreadable, $"this file could not be read: {cause.Message}");

    internal static ContentError Fault(string pack, string path, ContentErrorKind kind, string message) =>
        new(kind, ContentStage.Reading, new ContentLocation(pack, path, 0, 0), message);

    /// <summary>
    /// Why <paramref name="path"/> cannot join the paths already in <paramref name="byFoldedPath"/>, or
    /// null when it can. One rule for both kinds of pack: a path twice over is something only an archive can
    /// hold, and two paths differing only in case are files on Linux and one file on Windows and macOS.
    /// </summary>
    internal static ContentError? PathClash(string pack, string path, Dictionary<string, string> byFoldedPath)
    {
        if (!byFoldedPath.TryGetValue(path, out var first))
        {
            return null;
        }

        var clash = string.Equals(first, path, StringComparison.Ordinal)
            ? Fault(
                pack,
                first,
                ContentErrorKind.PathTwiceInPack,
                "two files of this pack have the same path, so which of them a path means would depend on "
                + "the reader")
            : Fault(
                pack,
                first,
                ContentErrorKind.PathsDifferOnlyInCase,
                "two files of this pack have paths that differ only in case, so which file a path means "
                + "would depend on the machine");

        // The pack is listed in ordinal order, so the path the error leads with is the same one on every
        // machine whichever of the two was handed over first.
        return clash with { Also = new ContentLocation(pack, path, 0, 0) };
    }

    /// <summary>
    /// Names the pack by the ID its manifest declares, once that manifest has been read. A pack is opened
    /// under the folder or archive name it was found under, because a pack whose manifest cannot be read has
    /// no ID a fault could name; naming the pack already open afterwards is what lets a set be read once and
    /// still have every file, every value and every later fault name the pack a modder knows it by.
    /// </summary>
    internal void NameByTheIdItDeclares(string id) => Pack = id;

    /// <summary>
    /// Copies a file's bytes out of <paramref name="source"/> a chunk at a time, stopping with a fault as
    /// soon as what has arrived passes a limit. The bytes themselves decide, never a size declared anywhere.
    /// </summary>
    /// <param name="path">The file being read, named in a fault.</param>
    /// <param name="source">The bytes, read to its end.</param>
    /// <param name="capacityBytes">
    /// What to size the buffer for, bounded by the caller: a size a pack declares may size a buffer, never
    /// decide whether a read goes on.
    /// </param>
    /// <param name="otherLimits">
    /// Asked with the bytes so far after every chunk; the fault it gives back stops the read. This is where
    /// an archive weighs the limits only an archive has.
    /// </param>
    internal PackFileResult CopyWithinTheLimits(
        string path,
        Stream source,
        int capacityBytes,
        Func<long, ContentError?> otherLimits)
    {
        // The chunk is borrowed rather than allocated per file: it is 64 KB whatever the file's size, and a
        // load reads a manifest of a few hundred bytes for every pack a player has, which measured 12.8 MB of
        // garbage for 200 of them and left the tick's time at the mercy of a collection (progress.md, T12).
        // The pool holds nothing a result can depend on: a read only ever gives back the bytes it just put
        // there, so a borrowed buffer's old contents reach no file and no value (.claude/rules/determinism.md).
        var chunk = ArrayPool<byte>.Shared.Rent(ChunkBytes);
        try
        {
            return CopyThrough(chunk, path, source, capacityBytes, otherLimits);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }
    }

    // The copy itself, with the chunk it reads through handed in. The bytes that arrive decide where a read
    // stops, never a size declared anywhere: the limits are weighed after every chunk.
    private PackFileResult CopyThrough(
        byte[] chunk,
        string path,
        Stream source,
        int capacityBytes,
        Func<long, ContentError?> otherLimits)
    {
        var buffered = new MemoryStream(capacityBytes);
        var total = 0L;
        int read;
        while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            total += read;
            if (total > Limits.MaxFileBytes)
            {
                return new PackFileResult(
                    default,
                    Fault(
                        Pack,
                        path,
                        ContentErrorKind.FileTooLarge,
                        FormattableString.Invariant(
                            $"a file of a pack cannot hold more than {Limits.MaxFileBytes} bytes")));
            }

            if (otherLimits(total) is { } fault)
            {
                return new PackFileResult(default, fault);
            }

            buffered.Write(chunk, 0, read);
        }

        // The buffer itself rather than a copy of it: the bytes go straight to the reader, which keeps them.
        return new PackFileResult(buffered.GetBuffer().AsMemory(0, (int)total), null);
    }
}
