// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One value code fills a text's <c>{name}</c> placeholder with: the name the wording wrote between the
/// braces, and the characters to put there. A struct of two strings, so a frame can hand a span of them to
/// <see cref="TextLibrary.Fill"/> without allocating anything.
/// </summary>
/// <param name="Name">The name between the braces, matched exactly.</param>
/// <param name="Value">What to write where the placeholder is.</param>
public readonly record struct TextValue(string Name, string Value);
