// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The text a screen's widgets hold as a switch of the look begins: a table's cells and headers, a chart's
/// labels, a field's text, whatever no wording says. Each run keeps the kind and the style class of its
/// widget and the size that widget draws at by itself, because what size a new look gives it is known only
/// once that look has loaded. Filled on the frame thread by <see cref="PresentationSwitch.Begin"/> through
/// <see cref="WidgetType.WriteShownText"/>, and read by the load after it.
/// </summary>
public sealed class ShownText
{
    /// <summary>
    /// Every character a number is written with. A number on screen may be another one by the frame the new
    /// look arrives in, so a run holding one digit stands for all of them.
    /// </summary>
    public const string NumberCharacters = "0123456789-.";

    private readonly Dictionary<ShownRun, HashSet<int>> _characters = [];
    private NamespacedId _kind;
    private string? _styleClass;

    internal ShownText()
    {
    }

    /// <summary>The characters shown, by the widgets that show them.</summary>
    internal IReadOnlyDictionary<ShownRun, HashSet<int>> Characters => _characters;

    /// <summary>
    /// Adds text a widget draws. A kind calls this for every run it draws that the player could see now.
    /// </summary>
    /// <param name="text">The text, which is copied.</param>
    /// <param name="ownPixelSize">The size the widget draws it at where no style says another.</param>
    /// <param name="theStyleSizesIt">
    /// Whether the kind draws it at the <see cref="ResolvedStyle.FontSize"/> of its widget's style where that
    /// style sets one, rather than always at <paramref name="ownPixelSize"/>.
    /// </param>
    public void Add(ReadOnlySpan<char> text, int ownPixelSize, bool theStyleSizesIt)
    {
        var run = new ShownRun(_kind, _styleClass, ownPixelSize, theStyleSizesIt);
        if (!_characters.TryGetValue(run, out var characters))
        {
            characters = [];
            _characters.Add(run, characters);
        }

        AddTheCharactersOf(text, characters);
        if (text.ContainsAnyInRange('0', '9'))
        {
            AddTheCharactersOf(NumberCharacters, characters);
        }
    }

    /// <summary>Says which widget the text added next belongs to, by what a theme styles it by.</summary>
    internal void StartAWidget(NamespacedId kind, string? styleClass)
    {
        _kind = kind;
        _styleClass = styleClass;
    }

    private static void AddTheCharactersOf(ReadOnlySpan<char> text, HashSet<int> characters)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            characters.Add(rune.Value);
        }
    }

    /// <summary>What decides the size a run of text is drawn at once a theme is known.</summary>
    internal readonly record struct ShownRun(
        NamespacedId Kind, string? StyleClass, int OwnPixelSize, bool TheStyleSizesIt);
}
