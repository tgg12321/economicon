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

    private static List<string> SplitDefsText(
        List<BoundDef> defs, BoundDef[] bySlot, DefTypeRegistry defTypes, CanonicalFields fields, int threshold)
    {
        var files = new List<string>();
        var bodies = new List<string>();
        long bytes = ArrayStart.Length + ArrayEnd.Length;
        foreach (var def in defs)
        {
            // Build each def inside an array with the existing writer, retaining its indentation.
            var single = DefsText([def], bySlot, defTypes, fields);
            var body = single[ArrayStart.Length..^ArrayEnd.Length];
            var bodyBytes = Encoding.UTF8.GetByteCount(body);
            if (bodies.Count > 0 && bytes + DefSeparator.Length + bodyBytes > threshold)
            {
                files.Add(ArrayStart + string.Join(DefSeparator, bodies) + ArrayEnd);
                bodies.Clear();
                bytes = ArrayStart.Length + ArrayEnd.Length;
            }

            bytes += bodyBytes + (bodies.Count == 0 ? 0 : DefSeparator.Length);
            bodies.Add(body);
        }

        files.Add(bodies.Count == 0 ? "[]\n" : ArrayStart + string.Join(DefSeparator, bodies) + ArrayEnd);
        return files;
    }

    private static string DefsText(
        List<BoundDef> defs, BoundDef[] bySlot, DefTypeRegistry defTypes, CanonicalFields fields)
    {
        var text = new CanonicalText();
        text.StartArray();
        foreach (var def in defs)
        {
            WriteDef(text, def, bySlot, defTypes, fields);
        }

        text.EndArray();
        return text.Done();
    }
}
