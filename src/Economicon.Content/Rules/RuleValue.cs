// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A value a module lets rules name, such as <c>sample.stock</c>: its type and what rules may do with it.
/// Everything is refused unless the module allows it.
/// </summary>
public sealed class RuleValue
{
    public RuleValue(string name, RuleValueType type)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        Type = type;
    }

    /// <summary>The name a rule writes: words joined by dots, never starting with <c>self.</c>.</summary>
    public string Name { get; }

    public RuleValueType Type { get; }

    /// <summary>A formula or a condition may read it.</summary>
    public bool Readable { get; init; }

    /// <summary>An effect may set it, and add to it when it is a number.</summary>
    public bool Writable { get; init; }

    /// <summary>A modifier may add to it. Numbers only.</summary>
    public bool AcceptsAdd { get; init; }

    /// <summary>A modifier may multiply it. Numbers only.</summary>
    public bool AcceptsMultiply { get; init; }
}
