// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a load's packs would draw a game in: its screens, its themes and its text tables, each a page of its
/// own with what it holds in all (.claude/rules/visibility.md). The three are built in one pass over the
/// load's defs, which is why they are one answer and not three.
/// </summary>
/// <param name="Screens">Every screen of the load, with the pack it came from.</param>
/// <param name="Themes">Every theme of the load, with the pack it came from.</param>
/// <param name="TextTables">Every language of the load and the wordings written in it.</param>
internal sealed record PresentationListing(
    ScreenListing Screens, ThemeListing Themes, TextTableListing TextTables);
