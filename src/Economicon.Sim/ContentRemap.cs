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

    // What one reference is in bytes, the same in a store's bytes and in a command's payload: a reference is
    // its number, and its byte format is its memory layout (ContentRef).
    private const int ContentRefBytes = sizeof(long);

    // This run's dense ID for each saved one, indexed by the saved dense ID: Gone where this run has not the
    // name the save gave that number.
    private readonly int[] _currentOfSaved;

    private readonly IdTableSection _savedNames;

    // How many references the saved stores hold to each saved dense ID the content loaded here has not,
    // indexed by the saved dense ID, or none when every name the save gave a number is content here. The
    // walk counts rather than stopping at the first, so a refusal lists every missing name with its own
    // count; it is made once per load, and nothing is allocated per reference.
    private readonly long[]? _stateReferences;

    // The same count for the saved commands that have not been applied yet, kept apart from the state's own
    // so a game can tell state that already holds the content from an order still waiting to act on it
    // (questions.md, A1). Allocated exactly when the state's count is.
    private readonly long[]? _commandReferences;

    private ContentRemap(int[] currentOfSaved, IdTableSection savedNames, bool anythingIsGone)
    {
        _currentOfSaved = currentOfSaved;
        _savedNames = savedNames;
        _stateReferences = anythingIsGone ? new long[currentOfSaved.Length] : null;
        _commandReferences = anythingIsGone ? new long[currentOfSaved.Length] : null;
    }

    /// <summary>
    /// The remap a restore from <paramref name="savedNames"/> into a world over <paramref name="defs"/> needs,
    /// or none when its references can be restored as they are: when the save names no content, or when every
    /// name the save gave a number still has that number here. A load that gets none copies and walks nothing.
    /// A world over no content at all is not one of those: it is every pack of the save gone at once, and
    /// what it needs is the walk that counts what is missing and refuses the load.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The saved content names are not one name per dense ID from zero, which is what a saved state's content
    /// section is.
    /// </exception>
    internal static ContentRemap? NeededFor(IdTableSection? savedNames, DefDatabase defs)
    {
        if (savedNames is null || savedNames.Count == 0)
        {
            return null;
        }

        var currentOfSaved = new int[savedNames.Count];
        Array.Fill(currentOfSaved, Unnamed);
        var moved = false;
        var anythingIsGone = false;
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
            anythingIsGone |= currentOfSaved[saved] == Gone;
        }

        var hole = Array.IndexOf(currentOfSaved, Unnamed);
        if (hole >= 0)
        {
            throw Refused(FormattableString.Invariant(
                $"the saved content numbered {hole} has no name, and a saved state names every piece of content it numbers"));
        }

        return moved ? new ContentRemap(currentOfSaved, savedNames, anythingIsGone) : null;
    }

    /// <summary>
    /// Rewrites the <paramref name="count"/> content references that sit in <paramref name="bytes"/> from
    /// <paramref name="firstByte"/>, one every <paramref name="stride"/> bytes, to the numbers this run gives
    /// the content they name. A reference to no content is left exactly as its bytes are.
    /// <paramref name="store"/> is the store the bytes are of, for what a refusal says.
    /// A reference to content the content loaded here has not is left as its bytes are and counted, for
    /// <see cref="WhatIsMissing"/> to list once every store has been walked.
    /// </summary>
    /// <exception cref="ByteFormatException">A reference names content the saved state does not number.</exception>
    internal void Rewrite(Span<byte> bytes, int firstByte, int stride, int count, NamespacedId store)
    {
        for (var n = 0; n < count; n++)
        {
            RewriteOne(bytes[(firstByte + (n * stride))..], _stateReferences, "store", store);
        }
    }

    /// <summary>
    /// Rewrites the content references a saved command's <paramref name="payload"/> carries, which lie at
    /// <paramref name="referencesAt"/> (<see cref="CommandPayloadLayout"/>), the same way
    /// <see cref="Rewrite"/> does a store's. <paramref name="type"/> is the command's type, for what a
    /// refusal says and what a missing name is counted under.
    /// </summary>
    /// <exception cref="ByteFormatException">A reference names content the saved state does not number.</exception>
    internal void RewriteCommandPayload(Span<byte> payload, int[] referencesAt, NamespacedId type)
    {
        // Bytes too few to hold the input's own fields are not that input's bytes: they cannot read as it,
        // so the tick that applies the command rejects it (CommandRejections.UnreadablePayload) and it never
        // acts on content at all. The offsets rise, so the last one standing for all of them.
        if (referencesAt.Length == 0 || referencesAt[^1] + ContentRefBytes > payload.Length)
        {
            return;
        }

        foreach (var at in referencesAt)
        {
            RewriteOne(payload[at..], _commandReferences, "a command of type", type);
        }
    }

    // One reference where it lies: this run's number in its place, a reference to no content left exactly as
    // its bytes are, and a reference to content that is gone left as it is and counted into counts. What
    // holds the reference is named only by what a refusal and a missing count say of it.
    private void RewriteOne(Span<byte> at, long[]? counts, string what, NamespacedId named)
    {
        var reference = MemoryMarshal.Read<ContentRef>(at);
        if (!reference.HasContent)
        {
            return;
        }

        var saved = reference.DenseId;
        if (saved >= _currentOfSaved.Length)
        {
            throw Refused(FormattableString.Invariant(
                $"{what} '{named}' holds a reference to the content numbered {saved}, and the saved state names {_currentOfSaved.Length} pieces of content"));
        }

        var current = _currentOfSaved[saved];
        if (current == Gone)
        {
            // Counted, not refused here: the whole list of what is missing is worth more to a game than the
            // first name the walk came across, and the restore is refused for either (goal.md, "Save after a
            // needed mod is removed").
            counts![saved]++;
            return;
        }

        if (current != saved)
        {
            MemoryMarshal.Write(at, ContentRef.Of(current));
        }
    }

    /// <summary>
    /// What the walked stores and commands refer to and the content loaded here has not, or none when every
    /// reference they hold names content loaded here. A save that names content this run has not but refers
    /// to none of it gives none: a pack nothing needs does not have to be loaded (goal.md, "Removing an
    /// unused pack still permits loading").
    /// </summary>
    internal MissingContent? WhatIsMissing()
    {
        if (_stateReferences is null)
        {
            return null;
        }

        var names = new NamespacedId[_stateReferences.Length];
        var savedOf = new int[_stateReferences.Length];
        var missing = 0;
        for (var saved = 0; saved < _stateReferences.Length; saved++)
        {
            var referred = _stateReferences[saved] + _commandReferences![saved];
            if (referred > 0 && _savedNames.TryGetName(saved, out var name))
            {
                names[missing] = name;
                savedOf[missing] = saved;
                missing++;
            }
        }

        if (missing == 0)
        {
            return null;
        }

        // Ordinal by pack:name, so the same save missing the same content gives the same list wherever it is
        // read (.claude/rules/determinism.md). Sorted as two arrays rather than with a comparison delegate,
        // which the compiler would cache in a static field of this assembly (SimStaticStateTests).
        Array.Sort(names, savedOf, 0, missing);
        var ids = new List<MissingContentId>(missing);
        for (var at = 0; at < missing; at++)
        {
            var saved = savedOf[at];
            ids.Add(new MissingContentId(names[at], _stateReferences[saved], _commandReferences![saved]));
        }

        return new MissingContent(PacksGoneOf(ids), ids);
    }

    // The packs of ids that nothing of the save resolved under: a pack is gone when not one name the save
    // held under it is content loaded here. A pack that is loaded and dropped a def is not gone, and saying
    // it were would send a game after a pack the player already has.
    private List<string> PacksGoneOf(List<MissingContentId> ids)
    {
        var loaded = new HashSet<string>(StringComparer.Ordinal);
        for (var entry = 0; entry < _savedNames.Count; entry++)
        {
            if (_currentOfSaved[_savedNames.DenseIdAt(entry)] != Gone)
            {
                loaded.Add(_savedNames.NameAt(entry).Pack);
            }
        }

        var gone = new List<string>();
        for (var at = 0; at < ids.Count; at++)
        {
            var pack = ids[at].Name.Pack;
            if (!loaded.Contains(pack) && !gone.Contains(pack))
            {
                gone.Add(pack);
            }
        }

        gone.Sort(StringComparer.Ordinal);
        return gone;
    }

    // A saved state whose content references cannot be put on this run's numbering is bytes this world cannot
    // take, which is the one exception reading bytes back raises (design section 8).
    private static ByteFormatException Refused(string reason) =>
        new($"Restoring a world, putting its saved content references on this run's content: {reason}.", 0, "ContentRemap");
}
