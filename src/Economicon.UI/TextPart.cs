// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One piece of a wording, as the load parsed it: either characters to copy as they are, or the name of a
/// placeholder code fills. A wording is parsed into these once, when it loads, so filling one is copying
/// spans and never reading braces again (work/m5-themes-text/goal.md, <i>Placeholders</i>).
/// </summary>
/// <param name="Text">The characters to copy, or the name between the braces when this is a placeholder.</param>
/// <param name="IsSlot">Whether this is a placeholder rather than characters of the wording itself.</param>
internal readonly record struct TextPart(string Text, bool IsSlot);
