// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>One compiled rule of a loaded pack set, beside the place in a content file it came from.</summary>
/// <param name="Def">The def that carries the rule, as its file names it.</param>
/// <param name="Field">The field of that def the rule is in, a list item by its place in the list.</param>
/// <param name="Kind">Whether it is a formula, a condition, a modifier or an effect.</param>
/// <param name="Pack">The pack the rule was written in.</param>
/// <param name="File">The file of that pack, as the pack names it. Named as a rule's own position names it.</param>
/// <param name="Line">The line the rule starts on, counting from 1.</param>
/// <param name="Column">The column its first character is in, counting from 1.</param>
/// <param name="Compiled">What it compiled to, as the engine's own printer writes it.</param>
internal sealed record RuleListed(
    string Def,
    string Field,
    string Kind,
    string Pack,
    string File,
    int Line,
    int Column,
    [property: JsonConverter(typeof(PrintedRuleJson))] string Compiled);
