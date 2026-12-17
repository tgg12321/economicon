// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Content;

public sealed partial class CanonicalContent
{
    // A quarter of the default file limit. Never use configurable limits here: the canonical bytes,
    // and therefore the content fingerprint, must not depend on the caller's settings.
    private const int DefsFileByteThreshold = 16 * 1024 * 1024;
    private const string DefsFile = "defs/defs.json";
    private const string ArrayStart = "[\n";
    private const string ArrayEnd = "\n]\n";
    private const string DefSeparator = ",\n";

    private static IEnumerable<CanonicalFile> DefsFiles(
        string pack, List<BoundDef> defs, BoundDef[] bySlot,
        DefTypeRegistry defTypes, CanonicalFields fields, int threshold)
    {
        var texts = SplitDefsText(defs, bySlot, defTypes, fields, threshold);
        for (var index = 0; index < texts.Count; index++)
        {
            var path = texts.Count == 1
                ? DefsFile
                : FormattableString.Invariant($"defs/defs-{index + 1:D4}.json");
            yield return new CanonicalFile($"{pack}/{path}", texts[index]);
        }
    }

    /// <summary>
    /// The defs as one array, cut into files of at most <paramref name="threshold"/> bytes at def boundaries.
    /// The array is written once, into one builder, and each file is a slice of it between the two characters
    /// that separate two defs: a def reads the same wherever it lands, because every file is an array of its
    /// own and the writer indents a def one level inside an array either way.
    /// </summary>
    private static List<string> SplitDefsText(
        List<BoundDef> defs, BoundDef[] bySlot, DefTypeRegistry defTypes, CanonicalFields fields, int threshold)
    {
        var text = new CanonicalText();
        text.StartArray();

        // Where each def's text ends, so a cut can be made between two of them without building either again.
        var ends = new List<int>(defs.Count);
        foreach (var def in defs)
        {
            WriteDef(text, def, bySlot, defTypes, fields);
            ends.Add(text.Length);
        }

        text.EndArray();
        var written = text.Done();
        return ends.Count == 0 ? [written] : CutBetweenDefs(written, ends, threshold);
    }

    // A file holds as many whole defs as fit: the def that would take it over the threshold starts the next
    // one, and a def that is over the threshold on its own gets a file to itself. What is counted is UTF-8
    // bytes, which is what the file holds, and not the characters the text is measured in.
    private static List<string> CutBetweenDefs(string written, List<int> ends, int threshold)
    {
        var files = new List<string>();
        var fileStart = ArrayStart.Length;
        var defStart = ArrayStart.Length;
        long bytes = ArrayStart.Length + ArrayEnd.Length;
        var defsInFile = 0;
        for (var index = 0; index < ends.Count; index++)
        {
            var defBytes = Encoding.UTF8.GetByteCount(written.AsSpan(defStart, ends[index] - defStart));
            if (defsInFile > 0 && bytes + DefSeparator.Length + defBytes > threshold)
            {
                files.Add(Sliced(written, fileStart, ends[index - 1]));
                fileStart = defStart;
                bytes = ArrayStart.Length + ArrayEnd.Length;
                defsInFile = 0;
            }

            bytes += defBytes + (defsInFile == 0 ? 0 : DefSeparator.Length);
            defsInFile++;
            defStart = ends[index] + DefSeparator.Length;
        }

        files.Add(Sliced(written, fileStart, ends[^1]));
        return files;
    }

    // One file holding every def is the array the builder already produced, with nothing to copy.
    private static string Sliced(string written, int start, int end) =>
        start == ArrayStart.Length && end == written.Length - ArrayEnd.Length
            ? written
            : string.Concat(ArrayStart, written.AsSpan(start, end - start), ArrayEnd);
}
