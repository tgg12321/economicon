// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Analyzers;

/// <summary>The kind of value a bound member holds, which decides which reader the generator writes for it.</summary>
internal enum BoundKind
{
    Text,
    Whole,
    FixedPoint,
    Truth,
    Rows,
}
