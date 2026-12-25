// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One screen a load's packs declared: the <c>pack:name</c> it is opened by, where it was written, and the
/// view model its widgets read, or null for a screen bound to nothing.
/// </summary>
internal sealed record ScreenListed(string Id, string Pack, string File, int Line, string? View);
