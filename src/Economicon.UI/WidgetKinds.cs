// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The kinds of widget one <see cref="WidgetTree"/> knows, each by the id a pack registered it under and by
/// the dense index the tree carries in every widget. A kind index means nothing outside the tree that
/// handed it out; whatever leaves the run carries the id.
/// </summary>
internal sealed class WidgetKinds
{
    private NamespacedId[] _ids;

    internal WidgetKinds(params NamespacedId[] ids) => _ids = ids;

    /// <summary>Answers the index this tree knows a kind by, registering the kind the first time it is asked.</summary>
    internal int For(NamespacedId id)
    {
        for (var kind = 0; kind < _ids.Length; kind++)
        {
            if (_ids[kind].Equals(id))
            {
                return kind;
            }
        }

        Array.Resize(ref _ids, _ids.Length + 1);
        _ids[^1] = id;
        return _ids.Length - 1;
    }

    /// <summary>Answers the id a kind index stands for, which is what anything outside this run reads.</summary>
    internal NamespacedId IdOf(int kind)
    {
        ThrowIfNotAKind(kind);
        return _ids[kind];
    }

    internal void ThrowIfNotAKind(int kind)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(kind);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(kind, _ids.Length);
    }
}
