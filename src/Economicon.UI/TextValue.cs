// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// One value code fills a text's <c>{name}</c> placeholder with: the name the wording wrote between the
/// braces, and either characters to put there or a number for the language's <see cref="NumberText"/> to
/// write. A struct of a string and eight bytes, so a frame can hand a span of them to
/// <see cref="TextLibrary.Fill"/> without allocating anything.
/// </summary>
public readonly record struct TextValue
{
    /// <summary>Takes the characters to put where the placeholder is.</summary>
    /// <param name="name">The name between the braces, matched exactly.</param>
    /// <param name="text">What to write where the placeholder is.</param>
    public TextValue(string name, string text)
    {
        Name = name;
        Text = text;
    }

    private TextValue(string name, TextNumber number)
    {
        Name = name;
        Number = number;
    }

    /// <summary>The name between the braces, matched exactly.</summary>
    public string Name { get; }

    /// <summary>The characters to write, or nothing when this value is the number in <see cref="Number"/>.</summary>
    public string? Text { get; }

    /// <summary>The number to write, when <see cref="Text"/> is nothing.</summary>
    public TextNumber Number { get; }

    /// <summary>Takes a whole number for the language in use to write.</summary>
    /// <param name="name">The name between the braces, matched exactly.</param>
    /// <param name="whole">The count, quantity or tick to write where the placeholder is.</param>
    public static TextValue Of(string name, long whole) => new(name, TextNumber.Of(whole));

    /// <summary>Takes an exact fraction for the language in use to write.</summary>
    /// <param name="name">The name between the braces, matched exactly.</param>
    /// <param name="fraction">The price, rate or ratio to write where the placeholder is.</param>
    public static TextValue Of(string name, Fixed64 fraction) => new(name, TextNumber.Of(fraction));
}
