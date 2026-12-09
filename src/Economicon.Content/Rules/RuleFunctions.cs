// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The functions a rule may call: the <c>DMath</c> members the epic approved, each overload with the argument
/// and result types it shipped with (<c>Sign</c>'s <see cref="int"/> is read as a <see cref="long"/>). The
/// list is closed by the owner's decision, so it is a table and not a registry.
/// </summary>
internal static class RuleFunctions
{
    private const RuleValueType Fixed = RuleValueType.Fixed64;
    private const RuleValueType Whole = RuleValueType.Whole;

    // Every overload of one name takes the same number of arguments; the checker's count error relies on it.
    private static readonly ImmutableArray<RuleFunction> All =
    [
        new("abs", Whole, [Whole]),
        new("abs", Fixed, [Fixed]),
        new("sign", Whole, [Whole]),
        new("sign", Whole, [Fixed]),
        new("min", Whole, [Whole, Whole]),
        new("min", Fixed, [Fixed, Fixed]),
        new("max", Whole, [Whole, Whole]),
        new("max", Fixed, [Fixed, Fixed]),
        new("clamp", Whole, [Whole, Whole, Whole]),
        new("clamp", Fixed, [Fixed, Fixed, Fixed]),
        new("floor", Whole, [Fixed]),
        new("ceiling", Whole, [Fixed]),
        new("round", Whole, [Fixed]),
        new("truncate", Whole, [Fixed]),
        new("sqrt", Fixed, [Fixed]),
        new("exp", Fixed, [Fixed]),
        new("log", Fixed, [Fixed]),
        new("pow", Fixed, [Fixed, Fixed]),
    ];

    /// <summary>Every function's name once, for the message that answers an unknown one.</summary>
    public static string Names { get; } =
        string.Join(", ", All.Select(function => function.Name).Distinct(StringComparer.Ordinal));

    /// <summary>The overloads of the function called <paramref name="name"/>; none when there is no such function.</summary>
    public static ImmutableArray<RuleFunction> Named(string name) =>
        [.. All.Where(function => string.Equals(function.Name, name, StringComparison.Ordinal))];
}
