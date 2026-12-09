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
    // And every overload of one name is one operation: a Fixed64 is held as its raw steps, on which Abs, Sign,
    // Min, Max and Clamp are what they are on a long (RuleOperation).
    private static readonly ImmutableArray<RuleFunction> All =
    [
        new("abs", Whole, [Whole], RuleOperation.Abs),
        new("abs", Fixed, [Fixed], RuleOperation.Abs),
        new("sign", Whole, [Whole], RuleOperation.Sign),
        new("sign", Whole, [Fixed], RuleOperation.Sign),
        new("min", Whole, [Whole, Whole], RuleOperation.Min),
        new("min", Fixed, [Fixed, Fixed], RuleOperation.Min),
        new("max", Whole, [Whole, Whole], RuleOperation.Max),
        new("max", Fixed, [Fixed, Fixed], RuleOperation.Max),
        new("clamp", Whole, [Whole, Whole, Whole], RuleOperation.Clamp),
        new("clamp", Fixed, [Fixed, Fixed, Fixed], RuleOperation.Clamp),
        new("floor", Whole, [Fixed], RuleOperation.Floor),
        new("ceiling", Whole, [Fixed], RuleOperation.Ceiling),
        new("round", Whole, [Fixed], RuleOperation.Round),
        new("truncate", Whole, [Fixed], RuleOperation.Truncate),
        new("sqrt", Fixed, [Fixed], RuleOperation.Sqrt),
        new("exp", Fixed, [Fixed], RuleOperation.Exp),
        new("log", Fixed, [Fixed], RuleOperation.Log),
        new("pow", Fixed, [Fixed, Fixed], RuleOperation.Pow),
    ];

    /// <summary>Every function's name once, for the message that answers an unknown one.</summary>
    public static string Names { get; } =
        string.Join(", ", All.Select(function => function.Name).Distinct(StringComparer.Ordinal));

    /// <summary>The overloads of the function called <paramref name="name"/>; none when there is no such function.</summary>
    public static ImmutableArray<RuleFunction> Named(string name) =>
        [.. All.Where(function => string.Equals(function.Name, name, StringComparison.Ordinal))];
}
