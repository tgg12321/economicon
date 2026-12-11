// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One option a verb takes: how it is written, what it is followed by where it takes a value, and what it
/// does. <c>econ help</c> prints these, so an agent learns how to call a verb without reading its code
/// (.claude/rules/visibility.md).
/// </summary>
/// <param name="Name">The option as it is typed, with its dashes.</param>
/// <param name="Argument">What follows it, or null where the option stands alone.</param>
/// <param name="Means">What it does, in one line.</param>
internal sealed record VerbOption(string Name, string? Argument, string Means)
{
    /// <summary>An option that stands alone, such as <c>--json</c>.</summary>
    public static VerbOption Alone(string name, string means) => new(name, Argument: null, means);

    /// <summary>The option and what follows it, as a usage line writes them.</summary>
    public override string ToString() => Argument is null ? Name : $"{Name} <{Argument}>";
}
