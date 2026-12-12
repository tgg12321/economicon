// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Content.Tests;

/// <summary>
/// How a canonical form is read back in a test: as one text a golden file can hold, and as the bytes of a
/// folder it was written to.
/// </summary>
internal static class WrittenForm
{
    /// <summary>Every file of the form, its path then its text, as one text a golden file can hold.</summary>
    public static string TextOf(CanonicalContent written)
    {
        var text = new StringBuilder();
        foreach (var (path, contents) in written.Files)
        {
            text.Append("--- ").Append(path).Append(" ---\n").Append(contents);
        }

        return text.ToString();
    }

    /// <summary>
    /// Every file under a written folder, by its path with forward slashes, and its bytes: the comparison
    /// two folders are judged byte for byte by.
    /// </summary>
    public static SortedDictionary<string, byte[]> BytesOf(string folder)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            files.Add(Path.GetRelativePath(folder, path).Replace('\\', '/'), File.ReadAllBytes(path));
        }

        return files;
    }

    /// <summary>
    /// Every def of a load with every field it holds, as a text two loads can be compared by: the values
    /// themselves, printed by the path that does not go through the canonical writer, so a value the writer
    /// wrote lossily shows up as a difference here. The place each value came from is left out, because a
    /// written pack holds its values in files of its own.
    /// </summary>
    public static string FieldsOf(ContentLoad load, DefTypeRegistry defTypes)
    {
        var text = new StringBuilder();
        // Each load lists its defs in the order its own files arrived in, and a written pack holds in one
        // file what came from several, so the comparison is by def and not by the order they were read.
        foreach (var def in load.Defs.OrderBy(def => def.Id))
        {
            text.Append(def.TypeId).Append(' ').Append(def.Id).Append('\n');
            foreach (var field in DefPrinter.FieldsOf(def, defTypes))
            {
                text.Append("  ").Append(field.Path).Append(" (").Append(field.Kind).Append(") = ")
                    .Append(field.Value).Append('\n');
            }
        }

        return text.ToString();
    }
}
