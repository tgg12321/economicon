// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One wording of one text, in one language, as a pack writes it. There is a def per text and language
/// rather than one def holding every language, because a patch replaces a list whole and a text holding its
/// languages in a list could not be reworded one language at a time (work/m5-themes-text/goal.md,
/// <i>Decisions already made</i>).
/// </summary>
public sealed record TextDef
{
    /// <summary>
    /// The <c>pack:name</c> of the text this is a wording of: what a widget asks for and what every language's
    /// wording of the same line shares. Text rather than a reference, because the text itself is no def for
    /// the loader to resolve a reference to - only its wordings are.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// The language this wording is in, as the code a language def of the load declares
    /// (<see cref="LanguageDef.Code"/>).
    /// </summary>
    public required string Language { get; init; }

    /// <summary>
    /// The wording itself, with <c>{name}</c> where code fills a value in. A brace of its own is written
    /// doubled, <c>{{</c> or <c>}}</c>, as in a .NET format string.
    /// </summary>
    public required string Value { get; init; }
}
