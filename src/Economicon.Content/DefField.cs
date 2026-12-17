// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One field of a def as a walk over its record reads it: where in the def it sits, what it holds and its
/// value as text. What a printed def and a state query over a loaded def both start from, each adding what
/// only it knows - a load adds the place the value was written at, a running world has none.
/// </summary>
/// <param name="Path">
/// The field as a def file writes it: a field of a nested record as <c>part.weight</c>, an item of a list as
/// <c>steps[2]</c>.
/// </param>
/// <param name="Kind">
/// What the field holds, as a word: <c>whole</c>, <c>step</c>, <c>truth</c>, <c>text</c>, <c>reference</c>,
/// <c>rule</c>, <c>modifier</c>, <c>effect</c>, <c>list</c> or <c>record</c>.
/// </param>
/// <param name="Value">
/// The value as text, culture-invariant: a reference as the target's <c>pack:name</c>, a list as how many
/// items it holds, a record as nothing at all, because its parts follow under their own paths.
/// </param>
/// <param name="Reference">
/// What a reference field holds: the dense ID of the def it names, which is that def's slot. No content for
/// every other kind of field.
/// </param>
internal readonly record struct DefField(string Path, string Kind, string Value, ContentRef Reference);
