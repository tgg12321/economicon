// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Analyzers;

/// <summary>
/// One column of a list property's rows: the field of the row struct it reads, and its kind. A struct rather
/// than a record, because netstandard2.0, which a compiler extension targets, has no IsExternalInit for a
/// record's setters.
/// </summary>
internal readonly struct BoundColumn(string fieldName, BoundKind kind)
{
    public string Field => fieldName;

    public BoundKind Kind => kind;
}
