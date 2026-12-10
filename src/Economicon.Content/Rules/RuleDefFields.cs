// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The fields of one def, as the rules that def carries name them with <c>self.</c>. A def's fields are fixed
/// once its content has loaded, so a rule's reference to one is folded into the compiled rule as a constant
/// and the evaluator never asks for it (progress.md, T8).
/// </summary>
internal sealed class RuleDefFields
{
    public RuleDefFields(NamespacedId typeId, NamespacedId id, ImmutableArray<RuleDefField> fields)
    {
        TypeId = typeId;
        Id = id;
        Fields = fields;
    }

    /// <summary>The def type, as a def file names it.</summary>
    public NamespacedId TypeId { get; }

    /// <summary>The def's own ID.</summary>
    public NamespacedId Id { get; }

    /// <summary>Every top-level field of the def, in the order its def type declares them.</summary>
    public ImmutableArray<RuleDefField> Fields { get; }

    /// <summary>
    /// The field of this name, or false when the def has none. A scan, which is right for the dozen or so
    /// fields of one def and what a bound def's own positions are read by.
    /// </summary>
    public bool TryFind(string name, out RuleDefField field)
    {
        foreach (var each in Fields)
        {
            if (string.Equals(each.Name, name, StringComparison.Ordinal))
            {
                field = each;
                return true;
            }
        }

        field = default;
        return false;
    }
}
