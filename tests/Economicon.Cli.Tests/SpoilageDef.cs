// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Cli.Tests;

/// <summary>
/// The def type a test pack writes its effects in: a list of effects on one registered value and nothing
/// else, which is all a def needs to carry to change a value a module brought.
/// </summary>
internal sealed record SpoilageDef
{
    /// <summary>The effects the def puts on the value, in the order the file writes them.</summary>
    public required IReadOnlyList<RuleEffect> Effects { get; init; }
}
