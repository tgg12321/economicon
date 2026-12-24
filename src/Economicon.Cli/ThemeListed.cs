// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One theme a load's packs declared: the <c>pack:name</c> a game or a player picks it by, where it was
/// written, and the theme it is built on, or null for one that stands alone.
/// </summary>
internal sealed record ThemeListed(string Id, string Pack, string File, int Line, string? BasedOn);
