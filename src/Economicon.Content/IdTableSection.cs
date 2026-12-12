// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One space of dense integers in an <see cref="IdTable"/>: the stores of a world, the loaded defs, or
/// whatever else a snapshot numbers. Each section numbers on its own, so a store and a def may share an
/// integer and neither says anything about the other.
/// </summary>
public sealed class IdTableSection
{
    // Ascending, so a dense ID is found by halving and the entries have one order whatever order they were
    // added in.
    private readonly int[] _denseIds;
    private readonly NamespacedId[] _names;

    // Looked up by name, never enumerated: the order the entries are read and written in is the order of
    // _denseIds (the determinism rule, .claude/rules/determinism.md).
    private readonly Dictionary<NamespacedId, int> _denseIdOfName;

    internal IdTableSection(NamespacedId id, int[] denseIds, NamespacedId[] names)
    {
        Id = id;
        _denseIds = denseIds;
        _names = names;
        _denseIdOfName = new Dictionary<NamespacedId, int>(denseIds.Length);
        for (var entry = 0; entry < denseIds.Length; entry++)
        {
            _denseIdOfName[names[entry]] = denseIds[entry];
        }
    }

    /// <summary>What the section numbers, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>How many dense IDs the section maps.</summary>
    public int Count => _denseIds.Length;

    /// <summary>The <paramref name="entry"/>th dense ID, counting in ascending order of the IDs themselves.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The section has no such entry.</exception>
    public int DenseIdAt(int entry)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entry);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(entry, _denseIds.Length);
        return _denseIds[entry];
    }

    /// <summary>The name of the <paramref name="entry"/>th dense ID, in the same order as <see cref="DenseIdAt"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The section has no such entry.</exception>
    public NamespacedId NameAt(int entry)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entry);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(entry, _names.Length);
        return _names[entry];
    }

    /// <summary>What <paramref name="denseId"/> named, or false when the section does not map it.</summary>
    public bool TryGetName(int denseId, out NamespacedId name)
    {
        var entry = Array.BinarySearch(_denseIds, denseId);
        name = entry < 0 ? default : _names[entry];
        return entry >= 0;
    }

    /// <summary>The dense ID <paramref name="name"/> was given, or false when the section does not map it.</summary>
    public bool TryGetDenseId(NamespacedId name, out int denseId) => _denseIdOfName.TryGetValue(name, out denseId);
}
