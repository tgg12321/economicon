// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The bytes of the pack <c>engine:content-read</c> reads: a manifest and a def file per def type, 5,000 defs
/// in each, generated from one fixed seed so the pack is the same bytes on every machine and in every
/// process - a measurement of the work and never of a pack that differs from the one the budget was set on
/// (.claude/rules/determinism.md). Apart from <see cref="ContentReadLoad"/>, which keeps the fixture on the
/// disk and runs the tick, so neither file outgrows the length the guard scan allows.
/// </summary>
internal static class ContentReadPack
{
    /// <summary>The pack every def of this load belongs to.</summary>
    public const string PackId = "contentread";

    // How many items every list field of the generated defs holds. The sample base pack's longest list is 3
    // and the binder's limit is 4096 (DefSet.MaxListLength): a def names the handful of other things it
    // relates to, so 3 is the shape content really has.
    private const int ItemsPerList = 3;

    // Any version of the game: the scenario measures reading and binding, and a pack the running version
    // ruled out would be a fault rather than a measurement.
    private const string EveryGameVersion = "(,)";

    // One state threaded through the whole generation, from a seed of its own, so the 20,000 defs are the
    // same bytes on every machine and in every process.
    private const ulong Seed = 0x434F_4E54_454E_5421;

    /// <summary>
    /// The def types' IDs, in the order their files are written. A file per type, so a fault in one type's
    /// file says which type it was without reading a def.
    /// </summary>
    public static readonly ImmutableArray<string> TypeIds = ["thing", "group", "part", "span"];

    // No byte-order mark and line feeds throughout, so a def file is the same bytes everywhere and the bytes
    // on the disk can be compared with the bytes the load would write.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// The pack's files, each at its path under the pack's folder and as the bytes it is written and
    /// compared as: the manifest, then a def file per type, in the order <see cref="TypeIds"/> names them.
    /// </summary>
    public static ImmutableArray<(string Path, byte[] Bytes)> Files()
    {
        var draw = new Draw(Seed);
        var files = ImmutableArray.CreateBuilder<(string Path, byte[] Bytes)>(ContentReadLoad.DefTypes + 1);
        files.Add((PackManifest.FileName, Manifest()));
        for (var type = 0; type < ContentReadLoad.DefTypes; type++)
        {
            files.Add((Path.Combine("defs", TypeIds[type] + ".json"), DefFile(type, draw)));
        }

        return files.MoveToImmutable();
    }

    /// <summary>The def type one of the pack's files holds, as a def file names it.</summary>
    public static NamespacedId TypeId(int type) => new($"{PackId}:{TypeIds[type]}");

    /// <summary>
    /// A def's own ID: the type's name and its place in that type's file, so 5,000 IDs of a type sort in the
    /// order they were written and a fault names the def a reader can find. Read by the lookup scenario too,
    /// which asks the database for each of these defs' slots (<see cref="DefsLookupLoad"/>).
    /// </summary>
    public static string DefId(int type, int def) =>
        FormattableString.Invariant($"{PackId}:{TypeIds[type]}-{def:00000}");

    // The manifest: a modder's own, the three required fields and nothing else.
    private static byte[] Manifest() =>
        Utf8.GetBytes(
            $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
                + $"  \"gameVersions\": \"{EveryGameVersion}\"\n}}\n");

    private static byte[] DefFile(int type, Draw draw)
    {
        var file = new StringBuilder("[\n");
        for (var def = 0; def < ContentReadLoad.DefsPerType; def++)
        {
            file.Append("  {\n");
            Quoted(file, "type", TypeId(type).ToString());
            Quoted(file, "id", DefId(type, def));
            AppendFields(type, def, file, draw);

            // A trailing comma on the last def as on every other, which a def file allows: one shape for
            // every def, and the reader is exercised on the comma the layout accepts.
            file.Append("  },\n");
        }

        file.Append("]\n");
        return Utf8.GetBytes(file.ToString());
    }

    private static void AppendFields(int type, int def, StringBuilder file, Draw draw)
    {
        switch (type)
        {
            case 0:
                Thing(def, file, draw);
                break;
            case 1:
                Group(def, file, draw);
                break;
            case 2:
                Part(def, file, draw);
                break;
            default:
                Span(def, file, draw);
                break;
        }
    }

    private static void Thing(int def, StringBuilder file, Draw draw)
    {
        Field(file, "count", draw.Whole());
        Field(file, "rate", draw.Step());
        Field(file, "enabled", draw.Truth());
        Quoted(file, "label", draw.Text());
        Quoted(file, "needs", Next(0, def));
        Quoted(file, "partOf", Next(0, def + 2));
        WholeList(file, "steps", draw);
        TextList(file, "labels", draw);
        Measure(file, "measure", draw);
        Quoted(file, "note", draw.Text());
    }

    private static void Group(int def, StringBuilder file, Draw draw)
    {
        Field(file, "size", draw.Whole());
        Field(file, "share", draw.Step());
        Field(file, "active", draw.Truth());
        Quoted(file, "name", draw.Text());
        Quoted(file, "head", Next(1, def));
        Quoted(file, "next", Next(1, def + 2));
        StepList(file, "rates", draw);
        TruthList(file, "flags", draw);
        MeasureList(file, "measures", draw);
        Quoted(file, "title", draw.Text());
    }

    private static void Part(int def, StringBuilder file, Draw draw)
    {
        Field(file, "amount", draw.Whole());
        Field(file, "part", draw.Step());
        Field(file, "whole", draw.Truth());
        Quoted(file, "key", draw.Text());
        Quoted(file, "of", Next(2, def));
        Quoted(file, "with", Next(2, def + 2));
        TruthList(file, "marks", draw);
        TextList(file, "words", draw);
        Measure(file, "span", draw);
        Quoted(file, "tag", draw.Text());
    }

    private static void Span(int def, StringBuilder file, Draw draw)
    {
        Field(file, "length", draw.Whole());
        Field(file, "step", draw.Step());
        Field(file, "open", draw.Truth());
        Quoted(file, "text", draw.Text());
        Quoted(file, "from", Next(3, def));
        Quoted(file, "to", Next(3, def + 2));
        WholeList(file, "points", draw);
        StepList(file, "stops", draw);
        Measure(file, "inner", draw);
        Quoted(file, "mark", draw.Text());
    }

    // A reference to another def of the same type, so every reference names a def the pack really holds and
    // the value is the kind a resolving stage will later look up (goal.md, *Out*: resolving is not this
    // goal's).
    private static string Next(int type, int def) => DefId(type, (def + 1) % ContentReadLoad.DefsPerType);

    private static void Field(StringBuilder file, string name, long value) =>
        Field(file, name, value.ToString(CultureInfo.InvariantCulture));

    private static void Field(StringBuilder file, string name, bool value) =>
        Field(file, name, value ? "true" : "false");

    private static void Field(StringBuilder file, string name, string written) =>
        file.Append("    \"").Append(name).Append("\": ").Append(written).Append(",\n");

    private static void Quoted(StringBuilder file, string name, string value) =>
        Field(file, name, string.Concat("\"", value, "\""));

    private static void WholeList(StringBuilder file, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = draw.Whole().ToString(CultureInfo.InvariantCulture);
        }

        Field(file, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static void StepList(StringBuilder file, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = draw.Step();
        }

        Field(file, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static void TruthList(StringBuilder file, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = draw.Truth() ? "true" : "false";
        }

        Field(file, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static void TextList(StringBuilder file, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = string.Concat("\"", draw.Text(), "\"");
        }

        Field(file, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static void Measure(StringBuilder file, string name, Draw draw) =>
        Field(file, name, Measure(draw));

    private static void MeasureList(StringBuilder file, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = Measure(draw);
        }

        Field(file, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static string Measure(Draw draw) =>
        FormattableString.Invariant($"{{ \"weight\": {draw.Step()}, \"limit\": {draw.Whole()} }}");


    // The generator the def values are drawn from, as an object rather than a state threaded by reference, so
    // a list of values is a loop and not a line per item: Knuth's MMIX constants for 64 bits, from a fixed
    // seed, whose high bits are the ones worth drawing from (LoadGenerator).
    private sealed class Draw(ulong seed)
    {
        private ulong _state = seed;

        /// <summary>A whole number a count field holds, small enough to read and far from any limit.</summary>
        public long Whole() => (long)(Drawn() % 1_000_000);

        /// <summary>A fixed-point number as its decimal text, four places, which is what a modder writes.</summary>
        public string Step()
        {
            var raw = Drawn() % 1_000_000;
            return FormattableString.Invariant($"{raw / 10_000}.{raw % 10_000:0000}");
        }

        public bool Truth() => (Drawn() & 1) == 0;

        /// <summary>A short label, as a text field of real content holds.</summary>
        public string Text() => FormattableString.Invariant($"t{Drawn() % 100_000:00000}");

        private ulong Drawn()
        {
            _state = LoadGenerator.Next(_state);
            return _state >> 33;
        }
    }
}
