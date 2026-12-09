// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Content;

/// <summary>Prints a compiled rule's steps, each beside the place in the content file it came from.</summary>
public static class RulePrinter
{
    /// <summary>A place as text: the pack, then <c>file:line:column</c>.</summary>
    internal static string Place(RulePosition position) =>
        string.Create(CultureInfo.InvariantCulture, $"{position.Pack} {position.File}:{position.Line}:{position.Column}");
}
