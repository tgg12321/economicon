// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>What a value in a def's tree is, before any def type has had a say about it.</summary>
internal enum DefValueKind
{
    /// <summary>A record: named fields, in the order they were written.</summary>
    Record,

    /// <summary>A list: values in the order they were written.</summary>
    List,

    /// <summary>Text, with the quotes and any escapes already resolved.</summary>
    Text,

    /// <summary>A number, kept as the digits that were written so the field's own type can be exact.</summary>
    Number,

    /// <summary><c>true</c>.</summary>
    True,

    /// <summary><c>false</c>.</summary>
    False,

    /// <summary><c>null</c>, which no field holds: it is a wrong value type wherever it appears.</summary>
    Null,
}
