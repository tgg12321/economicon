// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// One load of one save, split the way a game loads it (design section 6): <see cref="ReadTheSave"/> runs on
/// the worker the host hands in, and <see cref="RestoreTheWorld"/> on the thread that advances the world,
/// between two ticks. A host that draws while it loads reads <see cref="Progress"/> from any thread.
/// </summary>
/// <remarks>
/// The loader starts no thread of its own: a load that nothing drives has read nothing. It reads no clock
/// either, beyond the profiler the world was built with, in which each stage of a load is a zone of its own
/// (<see cref="SaveZones"/>) for a host that switched capturing on. The world must be parked between two
/// ticks for as long as either part runs, since the stores answer for their own bytes in both.
/// </remarks>
public sealed class SaveLoad
{
    private readonly Stream _from;
    private readonly World _into;
    private readonly SaveReadLimits _limits;
    private readonly SaveProgressCounter _progress = new();

    private Save? _read;

    /// <summary>
    /// A load of the save at <paramref name="from"/> into <paramref name="into"/>, a world built of the
    /// modules the save names.
    /// </summary>
    /// <param name="from">Where the save is read from, at the first of its bytes.</param>
    /// <param name="into">The world the save is restored into.</param>
    /// <param name="limits">What the save may not exceed.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public SaveLoad(Stream from, World into, SaveReadLimits limits)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(into);
        ArgumentNullException.ThrowIfNull(limits);
        _from = from;
        _into = into;
        _limits = limits;
    }

    /// <summary>
    /// How far the load has got, in the save's own bytes and chunks: nothing done and nothing known until
    /// <see cref="ReadTheSave"/> starts, and the whole save done once it has returned.
    /// </summary>
    public SaveProgress Progress => _progress.Read();

    /// <summary>
    /// Reads the save, decompresses its world, judges it against the world it is going into and pairs its
    /// stores with that world's. Everything a load refuses is refused here, on the thread that calls this,
    /// and the world is not changed by it: all that is left for the sim thread is
    /// <see cref="RestoreTheWorld"/>.
    /// </summary>
    /// <returns>
    /// What the save's state refers to and the content loaded here has not, or null when the save can be
    /// restored. A list means the load is over: nothing of the world has changed and
    /// <see cref="RestoreTheWorld"/> refuses, so a game shows the player which packs the save wants.
    /// </returns>
    /// <exception cref="ByteFormatException">
    /// The bytes are not a save this build reads, or they are not a save of this world.
    /// </exception>
    /// <exception cref="InvalidOperationException">A tick of the world is running.</exception>
    public MissingContent? ReadTheSave()
    {
        // What the file says it holds, so a host has a total to draw a bar against from the first reading. A
        // stream that cannot say gives none, and the bytes that really arrive are added when the read ends.
        var stated = _from.CanSeek ? _from.Length - _from.Position : 0;
        _progress.Starts(long.Min(stated, _limits.MaxSaveBytes), totalChunks: 0);

        using var whole = ReadTheBytes(stated);

        var save = Save.ReadInto(whole.GetBuffer().AsSpan(0, (int)whole.Length), _limits, _into, _progress);
        using (_into.Profiler.OpenZone(SaveZones.Check))
        {
            _into.CheckARestoreFrom(save.World, save.StoreVersions);
        }

        MissingContent? missing;
        using (_into.Profiler.OpenZone(SaveZones.Remap))
        {
            missing = _into.RemapWhatWasChecked(
                save.Session is { } session ? new SavedSessionCommands(session, _into) : null);
        }

        if (missing is not null)
        {
            // The save stays unread, so a host that goes on to restore anyway is told the save was not read
            // rather than restoring a world whose references name nothing.
            return missing;
        }

        _read = save;
        return null;
    }

    /// <summary>
    /// Puts the world back from the save <see cref="ReadTheSave"/> read, and gives back what the save said
    /// about itself and the session it was saved in. The world is at the saved tick afterwards and carries on
    /// from it, whatever it had run before. This is the one part a host runs on the thread that advances the
    /// world, where a tick has to wait for it.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The save has not been read yet, or a tick of the world is running.
    /// </exception>
    public LoadedSave RestoreTheWorld()
    {
        var save = _read
            ?? throw new InvalidOperationException(
                "A load was asked to restore a world before its save was read: a host reads the save on its "
                + "loading worker first, and restores between two ticks once that has returned.");

        using (_into.Profiler.OpenZone(SaveZones.Restore))
        {
            _into.RestoreWhatWasChecked();
        }

        _read = null;
        return new LoadedSave(save.Metadata, save.Session);
    }

    // The save's bytes, in a zone of their own so the report of a load tells reading the file apart from
    // what is done with what was read (SaveZones). The count of what really arrived is added here, where the
    // read has ended and the buffer knows its length.
    private MemoryStream ReadTheBytes(long stated)
    {
        using var zone = _into.Profiler.OpenZone(SaveZones.Read);
        var whole = WholeFile.Of(_from, _limits.MaxSaveBytes, "the save", _progress);
        _progress.AlsoHolds(long.Max(0, whole.Length - stated), totalChunks: 0);
        return whole;
    }
}
