// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One text table of a load: the wordings its packs wrote in one language. <paramref name="Language"/> is the
/// code a widget's text is looked up under, <paramref name="Id"/> and the place are the language def that
/// declared it, <paramref name="Fallback"/> is whether that def named itself the language a text falls back
/// to, and <paramref name="Wordings"/> is how many lines of this load are worded in it, from every pack.
/// </summary>
internal sealed record TextTableListed(
    string Language, string Id, string Pack, string File, int Line, bool Fallback, int Wordings);
