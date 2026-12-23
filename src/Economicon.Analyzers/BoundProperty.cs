// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Analyzers;

/// <summary>
/// One bound property, read down to the plain strings the generated lookup is built from. The declaration is
/// repeated rather than rebuilt, so the generated part cannot disagree with the written one over a modifier.
/// A struct rather than a record, for the reason <see cref="BoundColumn"/> gives.
/// </summary>
internal readonly struct BoundProperty(
    string name,
    string member,
    string modifiers,
    string declared,
    bool set,
    BoundKind kind,
    string? row,
    ImmutableArray<BoundColumn> columns)
{
    /// <summary>The name the property is bound under, which is what a widget asks for.</summary>
    public string Name => name;

    /// <summary>The property's own name in C#, which the generated members are named after.</summary>
    public string Member => member;

    public string Modifiers => modifiers;

    /// <summary>The property's type as written, fully qualified, for the implementing declaration.</summary>
    public string Declared => declared;

    /// <summary>Whether the property has a setter, and so a held value and a change version.</summary>
    public bool Set => set;

    public BoundKind Kind => kind;

    /// <summary>The row type of a list property, fully qualified; null for a value property.</summary>
    public string? Row => row;

    /// <summary>The columns of a list property's rows, in declaration order; empty for a value property.</summary>
    public ImmutableArray<BoundColumn> Columns => columns;
}
