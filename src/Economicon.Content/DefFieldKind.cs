// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What one field of a def type holds. These are the only kinds a def file can write, so the registry refuses
/// a def type with a field of any other C# type and the binder never meets one.
/// </summary>
internal enum DefFieldKind
{
    /// <summary>A whole number (<c>long</c>): a count, a limit, money.</summary>
    Whole,

    /// <summary>A fixed-point number (<c>Fixed64</c>): a price, a rate, a ratio.</summary>
    Step,

    /// <summary><c>true</c> or <c>false</c>.</summary>
    Truth,

    /// <summary>Text.</summary>
    Text,

    /// <summary>
    /// Another def, written as its <c>pack:name</c> and held as that def's dense ID (<c>ContentRef</c>).
    /// </summary>
    Reference,

    /// <summary>A list of any of these kinds.</summary>
    List,

    /// <summary>A nested record made of any of these kinds.</summary>
    Record,

    /// <summary>A rule, written as one expression in a text value: a formula or a condition.</summary>
    Rule,

    /// <summary>A modifier: a record of a target, a kind, a value and an optional gate.</summary>
    Modifier,

    /// <summary>An effect: the same record as a modifier, with its own kinds.</summary>
    Effect,

    /// <summary>Something no def file can write.</summary>
    Unsupported,
}
