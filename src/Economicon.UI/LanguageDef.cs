// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One language a pack brings, as a pack writes it. A text names the language of its wording by this def's
/// <see cref="Code"/>, so adding a language to a game is adding one of these and a wording def per line.
/// </summary>
public sealed record LanguageDef
{
    /// <summary>
    /// The code a wording names this language by: lowercase letters, digits and <c>-</c>, such as <c>en</c>
    /// or <c>pt-br</c>. It is the language's identity to content; the def's own ID is what a mod patches it by.
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// Whether this is the language a text falls back to when the language in use has no wording for it, or
    /// When two packs both name a default, the later in load order wins, as it does for a style's fields;
    /// when no language def says yes, the first language declared is the default. Every language def states
    /// it, because the loader binds an absent field to nothing and nothing is no answer for a truth field.
    /// </summary>
    public required bool IsDefault { get; init; }
}
