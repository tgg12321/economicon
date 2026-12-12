// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One field of a def as <see cref="DefPrinter"/> prints it: where in the def it sits, what it holds, its
/// value as text and the place in a content file that value came from.
/// </summary>
/// <param name="Path">
/// The field as a def file writes it and as a fault names it: a field of a nested record as
/// <c>part.weight</c>, an item of a list as <c>steps[2]</c>.
/// </param>
/// <param name="Kind">
/// What the field holds, as a word: <c>whole</c>, <c>step</c>, <c>truth</c>, <c>text</c>,
/// <c>reference</c>, <c>rule</c>, <c>modifier</c>, <c>effect</c>, <c>list</c> or <c>record</c>. A tool
/// reading a printed def matches on these.
/// </param>
/// <param name="Value">
/// The value as text, culture-invariant: a reference as the target's <c>pack:name</c>, a list as how many
/// items it holds, a record as nothing at all, because its parts follow under their own paths.
/// </param>
/// <param name="Where">The pack, file, line and column the value was written at.</param>
/// <param name="Reference">
/// What a reference field holds: the dense ID of the def it names, which is that def's slot. No content for
/// every other kind of field, and for a field whose own value is a list of references.
/// </param>
public readonly record struct PrintedDefField(
    string Path, string Kind, string Value, ContentLocation Where, ContentRef Reference);
