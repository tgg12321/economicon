// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Reads a save back (design section 6, the other side of <see cref="SaveWriter"/>): what the save says
/// about itself, which a browser lists without restoring anything, and the load that puts its world back
/// into a world a host has built.
/// </summary>
/// <remarks>
/// A save is untrusted input wherever it comes from, so both calls judge every number in it against the
/// caller's <see cref="SaveReadLimits"/> and against the bytes really there, and refuse through
/// <see cref="ByteFormatException"/>, which says where in the file the trouble is and what was being read.
/// </remarks>
public static class SaveReader
{
    /// <summary>
    /// Reads what the save at <paramref name="from"/> says about itself, and nothing of its world: the read
    /// stops at the head, so listing a folder of saves costs the first bytes of each file. A seekable stream
    /// is left standing where the world's bytes begin.
    /// </summary>
    /// <param name="from">Where the save is read from, at the first of its bytes.</param>
    /// <param name="limits">What the save may not exceed.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="ByteFormatException">The bytes are not a save this build reads.</exception>
    public static SaveMetadata ReadMetadata(Stream from, SaveReadLimits limits)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(limits);

        var head = new byte[int.Min(SaveFormat.HeadByteLimit, limits.MaxSaveBytes)];
        var start = from.CanSeek ? from.Position : 0;
        var read = from.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        var reader = new ByteReader(head.AsSpan(0, read));
        var metadata = SaveMetadata.ReadFrom(ref reader, limits);
        if (from.CanSeek)
        {
            from.Position = start + (read - reader.Remaining);
        }

        return metadata;
    }

    /// <summary>
    /// Restores the save at <paramref name="from"/> into <paramref name="into"/>, a world built of the
    /// modules the save names, and gives back what the save said about itself and the session it was saved
    /// in. The world is at the saved tick afterwards and carries on from it, whatever it had run before.
    /// </summary>
    /// <remarks>
    /// A save that cannot be restored is refused before any store of <paramref name="into"/> is written, so
    /// a world a load refuses is the world it was: the modules the save names are checked against the ones
    /// the world was built from while only the head has been read, and the stores and the queued commands
    /// are checked against the save before it is restored (<see cref="World.Restore(ISavedWorldState)"/>).
    /// </remarks>
    /// <param name="from">Where the save is read from, at the first of its bytes.</param>
    /// <param name="into">The world the save is restored into.</param>
    /// <param name="limits">What the save may not exceed.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ByteFormatException">
    /// The bytes are not a save this build reads, or they are not a save of this world.
    /// </exception>
    /// <exception cref="InvalidOperationException">A tick of <paramref name="into"/> is running.</exception>
    public static LoadedSave Load(Stream from, World into, SaveReadLimits limits)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(into);
        ArgumentNullException.ThrowIfNull(limits);

        // The same three steps a SaveLoad takes, run here on the calling thread and counted into nothing: a
        // host with nothing else to do while it loads gets a load that allocates the file and little else,
        // which BadSaveTests holds to a budget. A host that draws while it loads uses SaveLoad instead.
        using var whole = WholeFile.Of(from, limits.MaxSaveBytes, "the save");
        var save = Save.ReadInto(whole.GetBuffer().AsSpan(0, (int)whole.Length), limits, into);
        into.Restore(save.World, save.StoreVersions);
        return new LoadedSave(save.Metadata, save.Session);
    }
}
