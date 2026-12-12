// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Collects the entries of an <see cref="IdTable"/>. Two entries of one section that share a dense ID or a
/// <c>pack:name</c> are refused here, where the caller that added the second one can be told which other
/// entry it clashed with.
/// </summary>
public sealed class IdTableBuilder
{
    // In the order they were first added to, and looked up by their ID; the table itself sorts them, so the
    // order entries arrive in is in no byte of the table.
    private readonly List<DraftSection> _sections = [];
    private readonly Dictionary<NamespacedId, DraftSection> _draftOfSectionId = [];

    /// <summary>
    /// Maps <paramref name="denseId"/> to <paramref name="name"/> in the section
    /// <paramref name="section"/> names, making the section if this is its first entry.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="denseId"/> is negative.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="section"/> or <paramref name="name"/> has no text, or the section already maps
    /// <paramref name="denseId"/> or <paramref name="name"/>.
    /// </exception>
    public IdTableBuilder Add(NamespacedId section, int denseId, NamespacedId name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(denseId);
        RefuseAnIdWithNoText(section, nameof(section));
        RefuseAnIdWithNoText(name, nameof(name));

        if (!_draftOfSectionId.TryGetValue(section, out var draft))
        {
            draft = new DraftSection(section);
            _draftOfSectionId[section] = draft;
            _sections.Add(draft);
        }

        draft.Add(denseId, name);
        return this;
    }

    /// <summary>The table of everything added, which nothing can change afterwards.</summary>
    public IdTable Build() => new([.. _sections.OrderBy(static draft => draft.Id).Select(static draft => draft.Section())]);

    private static void RefuseAnIdWithNoText(NamespacedId id, string argument)
    {
        if (id == default)
        {
            throw new ArgumentException("An ID table's section and name are each 'pack:name', never the ID with no text.", argument);
        }
    }

    // One section while it is being collected: its entries in the order they were added, with both ways of
    // looking one up so that a clash is found as it arrives.
    private sealed class DraftSection(NamespacedId id)
    {
        private readonly List<(int DenseId, NamespacedId Name)> _entries = [];
        private readonly Dictionary<int, NamespacedId> _nameOfDenseId = [];
        private readonly Dictionary<NamespacedId, int> _denseIdOfName = [];

        public NamespacedId Id { get; } = id;

        public void Add(int denseId, NamespacedId name)
        {
            if (_nameOfDenseId.TryGetValue(denseId, out var taken))
            {
                throw new ArgumentException(
                    FormattableString.Invariant(
                        $"Section '{Id}' of the ID table already maps dense ID {denseId} to '{taken}', so it cannot map it to '{name}' as well."),
                    nameof(denseId));
            }

            if (_denseIdOfName.TryGetValue(name, out var given))
            {
                throw new ArgumentException(
                    FormattableString.Invariant(
                        $"Section '{Id}' of the ID table already maps '{name}' to dense ID {given}, so it cannot map it to {denseId} as well."),
                    nameof(name));
            }

            _nameOfDenseId[denseId] = name;
            _denseIdOfName[name] = denseId;
            _entries.Add((denseId, name));
        }

        public IdTableSection Section()
        {
            var sorted = _entries.OrderBy(static entry => entry.DenseId).ToArray();
            return new IdTableSection(
                Id,
                [.. sorted.Select(static entry => entry.DenseId)],
                [.. sorted.Select(static entry => entry.Name)]);
        }
    }
}
