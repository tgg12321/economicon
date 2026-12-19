// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The <c>pack:name</c> each dense content ID of a world restored from a saved state stands for, worked out
/// from the ID table the state carries beside its numbers. A restore puts every reference on the restoring
/// world's own numbering (<see cref="World.RemapWhatWasChecked"/>), so a number read out of such a world is
/// this run's; what the state meant by it is the name its own table gave the number it was saved under.
/// </summary>
/// <remarks>
/// Two states can only be compared by name, because a dense ID means nothing outside the run that assigned it
/// (moddability rule, "Stable, namespaced identity"). The saved table is the source and not the world's live
/// content database: the database names content this run loaded that the state never held, and a number the
/// state's own table does not name stands for content no reader can match.
/// </remarks>
public sealed class RestoredContentNames
{
    private readonly Dictionary<int, NamespacedId> _nameOfDenseId;

    private RestoredContentNames(Dictionary<int, NamespacedId> nameOfDenseId) => _nameOfDenseId = nameOfDenseId;

    /// <summary>Whether the state named no content at all, and so its numbers are all a reader has to go by.</summary>
    public bool NamesNothing => _nameOfDenseId.Count == 0;

    /// <summary>
    /// Whether restoring the state into the world put a number of this run's in the place of one the state
    /// held, which is what makes the bytes of a reference differ where the content it names does not.
    /// </summary>
    public bool Renumbered { get; private init; }

    /// <summary>
    /// What the content <paramref name="savedNames"/> names is numbered in <paramref name="world"/>, which is
    /// what a state carrying those names holds once it has been restored into that world. Names the state
    /// held that the world's content database has not are left out: no reference to them survives a restore,
    /// which refuses one that is live.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static RestoredContentNames Of(IdTableSection? savedNames, World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var count = savedNames?.Count ?? 0;
        var nameOfDenseId = new Dictionary<int, NamespacedId>(count);
        var renumbered = false;
        for (var entry = 0; entry < count; entry++)
        {
            var name = savedNames!.NameAt(entry);
            if (world.Defs.TryGetSlot(name, out var slot))
            {
                nameOfDenseId[slot] = name;
                renumbered |= slot != savedNames.DenseIdAt(entry);
            }
        }

        return new RestoredContentNames(nameOfDenseId) { Renumbered = renumbered };
    }

    /// <summary>
    /// The name the state gave the content this run numbers <paramref name="denseId"/>, or false where the
    /// state named no content of that number. Looked up and never walked, so what a reader makes of a world
    /// does not depend on the order a dictionary happens to hold its keys in (determinism rule).
    /// </summary>
    public bool TryGetName(int denseId, out NamespacedId name) => _nameOfDenseId.TryGetValue(denseId, out name);
}
