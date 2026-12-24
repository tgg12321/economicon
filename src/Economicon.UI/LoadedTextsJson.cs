// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// Writes a text library's loaded set as JSON, so an agent can see which languages a load brought, which one
/// is in use, which one every text falls back to, whose writing each language's numbers are shown in, and the
/// wording of each text in each language with the pack, file and line it came from, without a window to look
/// at.
/// </summary>
public static class LoadedTextsJson
{
    /// <summary>
    /// Writes the set as one JSON object: the language in use, the language texts fall back to, every
    /// language declared, and every text with one entry per language that words it.
    /// </summary>
    /// <param name="texts">The library whose loaded set to describe.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="texts"/> or <paramref name="output"/> is null.
    /// </exception>
    public static void Write(TextLibrary texts, Stream output)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString("language", texts.Language);
        writer.WriteString("defaultLanguage", texts.DefaultLanguage);
        WriteLanguages(writer, texts);
        WriteTexts(writer, texts);
        writer.WriteEndObject();
    }

    private static void WriteLanguages(Utf8JsonWriter writer, TextLibrary texts)
    {
        writer.WriteStartArray("languages");
        foreach (var language in texts.Languages)
        {
            writer.WriteStartObject();
            writer.WriteString("code", language.Code);
            writer.WriteBoolean("isDefault", language.IsDefault);

            // Whose digits a number of this language is shown in: the engine's invariant writing, or one a
            // game or a mod registered for it.
            writer.WriteBoolean("ownNumberFormat", texts.FormatsNumbersItself(language.Code));
            WriteWhere(writer, language.Id, language.Where);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // One entry per text, by the number a widget reads it by, with the wordings in the order the packs
    // declared them: what a modder chasing a line on screen back to its file needs.
    private static void WriteTexts(Utf8JsonWriter writer, TextLibrary texts)
    {
        writer.WriteStartArray("texts");
        foreach (var text in texts.Texts.Select(static each => each.Text).Distinct().Order())
        {
            writer.WriteStartObject();
            writer.WriteString("text", text.ToString());
            writer.WriteNumber("number", texts.NumberOf(text));
            writer.WriteStartArray("wordings");
            foreach (var wording in texts.Texts.Where(each => each.Text.Equals(text)))
            {
                writer.WriteStartObject();
                writer.WriteString("language", wording.Language);
                writer.WriteString("value", wording.Value);
                WriteWhere(writer, wording.Id, wording.Where);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteWhere(Utf8JsonWriter writer, NamespacedId def, ContentLocation where)
    {
        writer.WriteString("def", def.ToString());
        writer.WriteString("pack", where.Pack);
        writer.WriteString("file", where.Path);
        writer.WriteNumber("line", where.Line);
    }
}
