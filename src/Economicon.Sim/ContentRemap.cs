// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What this run's dense content IDs are for the dense IDs a saved state holds, worked out once per load from
/// the <c>pack:name</c> the save carries beside each of its numbers (design section 4.3: a dense ID means
/// nothing outside the run that assigned it). A load rewrites the references in the saved bytes through this
/// before any store is restored, so every restored reference names the content it was saved naming, whatever
/// the pack list did to the numbering.
/// </summary>
internal sealed class ContentRemap
{
    // What a saved dense ID whose name this run's content database has not maps to. A save may well name
    // content a removed pack held: only a live reference to it refuses the load.
    private const int Gone = -1;

    // No entry of the saved ID table gave this saved dense ID. The array is indexed by saved dense ID, so a
    // table that leaves a hole in 0..Count-1 would otherwise map that number to this run's first def.
    private const int Unnamed = -2;

    // This run's dense ID for each saved one, indexed by the saved dense ID: Gone where this run has not the
    // name the save gave that number.
    private readonly int[] _currentOfSaved;

    private readonly IdTableSection _savedNames;

    private ContentRemap(int[] currentOfSaved, IdTableSection savedNames)
    {
        _currentOfSaved = currentOfSaved;
        _savedNames = savedNames;
    }

    /// <summary>
    /// The remap a restore from <paramref name="savedNames"/> into a world over <paramref name="defs"/> needs,
    /// or none when its references can be restored as they are: when the save names no content, when the world
    /// holds none, or when every name the save gave a number still has that number here. A load that gets none
    /// copies and walks nothing.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The saved content names are not one name per dense ID from zero, which is what a saved state's content
    /// section is.
    /// </exception>
    internal static ContentRemap? NeededFor(IdTableSection? savedNames, DefDatabase defs)
    {
        if (savedNames is null || savedNames.Count == 0 || defs.Count == 0)
        {
            return null;
        }

        var currentOfSaved = new int[savedNames.Count];
        Array.Fill(currentOfSaved, Unnamed);
        var moved = false;
        for (var entry = 0; entry < savedNames.Count; entry++)
        {
            var saved = savedNames.DenseIdAt(entry);
            if (saved < 0 || saved >= currentOfSaved.Length)
            {
                throw Refused(FormattableString.Invariant(
                    $"the saved content '{savedNames.NameAt(entry)}' is numbered {saved}, and a saved state numbers its {savedNames.Count} pieces of content from 0"));
            }

            currentOfSaved[saved] = defs.TryGetSlot(savedNames.NameAt(entry), out var current) ? current : Gone;
            moved |= currentOfSaved[saved] != saved;
        }

        var hole = Array.IndexOf(currentOfSaved, Unnamed);
        if (hole >= 0)
        {
            throw Refused(FormattableString.Invariant(
                $"the saved content numbered {hole} has no name, and a saved state names every piece of content it numbers"));
        }

        return moved ? new ContentRemap(currentOfSaved, savedNames) : null;
    }

    /// <summary>
    /// Rewrites the <paramref name="count"/> content references that sit in <paramref name="bytes"/> from
    /// <paramref name="firstByte"/>, one every <paramref name="stride"/> bytes, to the numbers this run gives
    /// the content they name. A reference to no content is left exactly as its bytes are.
    /// <paramref name="store"/> is the store the bytes are of, for what a refusal says.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// A reference names content this run's content database has not, or content the saved state does not
    /// number.
    /// </exception>
    internal void Rewrite(Span<byte> bytes, int firstByte, int stride, int count, NamespacedId store)
    {
        for (var n = 0; n < count; n++)
        {
            var at = bytes[(firstByte + (n * stride))..];
            var reference = MemoryMarshal.Read<ContentRef>(at);
            if (!reference.HasContent)
            {
                continue;
            }

            var saved = reference.DenseId;
            if (saved >= _currentOfSaved.Length)
            {
                throw Refused(FormattableString.Invariant(
                    $"store '{store}' holds a reference to the content numbered {saved}, and the saved state names {_currentOfSaved.Length} pieces of content"));
            }

            var current = _currentOfSaved[saved];
            if (current == Gone)
            {
                _ = _savedNames.TryGetName(saved, out var name);
                throw Refused($"store '{store}' holds a reference to '{name}', which the content loaded here has not");
            }

            if (current != saved)
            {
                MemoryMarshal.Write(at, ContentRef.Of(current));
            }
        }
    }

    // A saved state whose content references cannot be put on this run's numbering is bytes this world cannot
    // take, which is the one exception reading bytes back raises (design section 8).
    private static ByteFormatException Refused(string reason) =>
        new($"Restoring a world, putting its saved content references on this run's content: {reason}.", 0, "ContentRemap");
}
