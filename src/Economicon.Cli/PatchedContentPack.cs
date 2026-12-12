// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The bytes of the mod pack <c>engine:patched-content-load</c> reads over <c>content-read</c>'s pack: a
/// manifest naming that pack as its dependency, and a def file per kind of change - 2,000 patches, 1,000
/// replaces, 500 removes and 5,000 defs of its own inheriting three levels deep (goal.md,
/// <c>Performance</c>). Generated from one fixed seed, so the pack is the same bytes on every machine and in
/// every process: a measurement of the work and never of a pack that differs from the one the budget was set
/// on (.claude/rules/determinism.md). Apart from <see cref="PatchedContentLoad"/>, which keeps the fixture on
/// the disk and runs the tick, so neither file outgrows the length the guard scan allows.
/// </summary>
internal static class PatchedContentPack
{
    /// <summary>The pack the mod's own defs and its changes belong to.</summary>
    public const string PackId = "contentreadmod";

    /// <summary>
    /// The def type the mod's own chains are defs of: <c>thing</c>, whose fields cover every merge rule an
    /// heir and a patch can reach - a scalar written over, a nested record merged field by field and a list
    /// replaced whole (questions.md, A3).
    /// </summary>
    public const int ChainType = 0;

    /// <summary>The def type the mod replaces defs of, whole.</summary>
    public const int ReplacedType = 1;

    /// <summary>The def type the mod patches defs of.</summary>
    public const int PatchedType = 2;

    /// <summary>The def type the mod removes defs of.</summary>
    public const int RemovedType = 3;

    /// <summary>
    /// The first def of the removed block. The removes are one unbroken run of IDs because every def of
    /// <c>content-read</c>'s pack is referred to by the def before it and the one three before it: a run
    /// leaves only three defs outside it pointing in, which the redirect patches below carry to defs that
    /// stay. Scattered removes would leave a thousand references hanging and the load would fault instead of
    /// measuring the work.
    /// </summary>
    public const int RemovedFrom = 4_000;

    // The defs just below the removed run, whose references point into it: the def one before it (its own
    // reference and its far one), and the two before that (their far ones). Their patches redirect those
    // fields to defs that stay, and they are patches of the 2,000 the shape names.
    private const int Redirects = 3;

    // How many items every list field of the mod's own defs holds, as content-read's defs hold
    // (ContentReadPack).
    private const int ItemsPerList = 3;

    // Any version of the game, as the pack this one changes is written for any.
    private const string EveryGameVersion = "(,)";

    // One state threaded through the whole generation, from a seed of its own, so the mod's 8,500 entries are
    // the same bytes on every machine and in every process.
    private const ulong Seed = 0x5041_5443_4845_4421;

    // The entry's own fields and the fields of the change it carries, indented as the def files of the pack
    // it changes are: a field a reader can find by eye, and a line of its own for every field, so a fault
    // and a field's provenance name the line it was written on.
    private const string EntryIndent = "    ";
    private const string BodyIndent = "      ";

    // No byte-order mark and line feeds throughout, so the pack is the same bytes everywhere and the bytes on
    // the disk can be compared with the bytes the load would write (ContentReadPack).
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// The pack's files, each at its path under the pack's folder: the manifest, then a file per kind of
    /// change, in the order a reader of the folder meets them.
    /// </summary>
    public static ImmutableArray<(string Path, byte[] Bytes)> Files()
    {
        var draw = new Draw(Seed);
        return
        [
            (PackManifest.FileName, Manifest()),
            (DefFile("added"), Added(draw)),
            (DefFile("patches"), Patched(draw)),
            (DefFile("replaces"), Replaced(draw)),
            (DefFile("removes"), Removed()),
        ];
    }

    /// <summary>
    /// A def of one of the mod's own chains: the root of chain <paramref name="chain"/> at level 0, and the
    /// heir at each level under it, each inheriting from the level above.
    /// </summary>
    public static string ChainId(int chain, int level) =>
        level == 0
            ? FormattableString.Invariant($"{PackId}:chain-{chain:00000}")
            : FormattableString.Invariant($"{PackId}:chain-{chain:00000}-{level}");

    private static string DefFile(string name) => Path.Combine("defs", name + ".json");

    // The manifest: a modder's own, and the pack it changes named as its dependency, which is what puts this
    // pack after it whatever order the folders are handed in (PackOrder).
    private static byte[] Manifest() =>
        Utf8.GetBytes(
            $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
                + $"  \"gameVersions\": \"{EveryGameVersion}\",\n"
                + $"  \"dependencies\": [\"{ContentReadPack.PackId}\"],\n"
                + "  \"carriesCode\": false\n}\n");

    // The mod's own defs: 1,250 chains of a root and three heirs under it, every heir writing the fields that
    // differ and inheriting the rest, so the resolving stage merges three times per chain.
    private static byte[] Added(Draw draw)
    {
        var file = new StringBuilder("[\n");
        for (var chain = 0; chain < PatchedContentLoad.Chains; chain++)
        {
            Root(chain, file, draw);
            for (var level = 1; level <= PatchedContentLoad.ChainLevels; level++)
            {
                Heir(chain, level, file, draw);
            }
        }

        file.Append("]\n");
        return Utf8.GetBytes(file.ToString());
    }

    // A chain's root writes every field of its type: a def with no parent is judged on its own fields alone,
    // so the two references of its type are its own too (questions.md, A11).
    private static void Root(int chain, StringBuilder file, Draw draw)
    {
        Begin(file, ChainType, ChainId(chain, 0), parent: null);
        Field(file, EntryIndent, "count", draw.Whole());
        Field(file, EntryIndent, "rate", draw.Step());
        Field(file, EntryIndent, "enabled", draw.Truth());
        Quoted(file, EntryIndent, "label", draw.Text());
        Quoted(file, EntryIndent, "needs", Standing(ChainType, chain));
        Quoted(file, EntryIndent, "partOf", Standing(ChainType, chain + 1));
        WholeList(file, EntryIndent, "steps", draw);
        TextList(file, EntryIndent, "labels", draw);
        Field(file, EntryIndent, "measure", Measure(draw));
        Quoted(file, EntryIndent, "note", draw.Text());
        End(file);
    }

    // An heir writes what differs at its level and nothing else: a scalar at the first, a field of the nested
    // record at the second and a whole list at the third, so one chain exercises each of the three merge
    // rules (questions.md, A3).
    private static void Heir(int chain, int level, StringBuilder file, Draw draw)
    {
        Begin(file, ChainType, ChainId(chain, level), ChainId(chain, level - 1));
        switch (level)
        {
            case 1:
                Field(file, EntryIndent, "count", draw.Whole());
                Quoted(file, EntryIndent, "label", draw.Text());
                break;
            case 2:
                Field(file, EntryIndent, "rate", draw.Step());
                Field(file, EntryIndent, "measure", Limit(draw));
                break;
            default:
                WholeList(file, EntryIndent, "steps", draw);
                Quoted(file, EntryIndent, "note", draw.Text());
                break;
        }

        End(file);
    }

    // The patches: a field and a field of a nested record on each of the defs of one type, and the three
    // redirects that carry the references pointing into the removed run to defs that stay.
    private static byte[] Patched(Draw draw)
    {
        var file = new StringBuilder("[\n");
        for (var def = 0; def < PatchedContentLoad.Patches - Redirects; def++)
        {
            Begin(file, PatchedType, ContentReadPack.DefId(PatchedType, def), parent: null);
            Change(file, "patch");
            Field(file, BodyIndent, "amount", draw.Whole());
            Field(file, BodyIndent, "span", Limit(draw));
            EndChange(file);
            End(file);
        }

        Redirect(file, RemovedFrom - 3, ownToo: false);
        Redirect(file, RemovedFrom - 2, ownToo: false);
        Redirect(file, RemovedFrom - 1, ownToo: true);
        file.Append("]\n");
        return Utf8.GetBytes(file.ToString());
    }

    // One def's references carried off the removed run. A def's `from` is the def after it and its `to` the
    // third after it (ContentReadPack): the three defs below the run all have their `to` pointing into it,
    // and the last of them has its `from` pointing in as well.
    private static void Redirect(StringBuilder file, int def, bool ownToo)
    {
        Begin(file, RemovedType, ContentReadPack.DefId(RemovedType, def), parent: null);
        Change(file, "patch");
        if (ownToo)
        {
            Quoted(file, BodyIndent, "from", Standing(RemovedType, 0));
        }

        Quoted(file, BodyIndent, "to", Standing(RemovedType, 1));
        EndChange(file);
        End(file);
    }

    // The replaces: a whole def of its own for each of the defs of one type, every field written, so nothing
    // of the def the other pack declared is kept (questions.md, A3).
    private static byte[] Replaced(Draw draw)
    {
        var file = new StringBuilder("[\n");
        for (var def = 0; def < PatchedContentLoad.Replaces; def++)
        {
            Begin(file, ReplacedType, ContentReadPack.DefId(ReplacedType, def), parent: null);
            Change(file, "replace");
            Field(file, BodyIndent, "size", draw.Whole());
            Field(file, BodyIndent, "share", draw.Step());
            Field(file, BodyIndent, "active", draw.Truth());
            Quoted(file, BodyIndent, "name", draw.Text());
            Quoted(file, BodyIndent, "head", Standing(ReplacedType, def + 1));
            Quoted(file, BodyIndent, "next", Standing(ReplacedType, def + 3));
            StepList(file, BodyIndent, "rates", draw);
            TruthList(file, BodyIndent, "flags", draw);
            MeasureList(file, BodyIndent, "measures", draw);
            Quoted(file, BodyIndent, "title", draw.Text());
            EndChange(file);
            End(file);
        }

        file.Append("]\n");
        return Utf8.GetBytes(file.ToString());
    }

    // The removes: the unbroken run of IDs described at RemovedFrom.
    private static byte[] Removed()
    {
        var file = new StringBuilder("[\n");
        for (var def = RemovedFrom; def < RemovedFrom + PatchedContentLoad.Removes; def++)
        {
            Begin(file, RemovedType, ContentReadPack.DefId(RemovedType, def), parent: null);
            file.Append(EntryIndent).Append("\"remove\": { },\n");
            End(file);
        }

        file.Append("]\n");
        return Utf8.GetBytes(file.ToString());
    }

    // A def of content-read's pack this mod leaves standing, so every reference it writes names a def the
    // load will find: the removed run is the top of its type's IDs, so anything below where it starts stands.
    private static string Standing(int type, int def) => ContentReadPack.DefId(type, def % RemovedFrom);

    private static void Begin(StringBuilder file, int type, string id, string? parent)
    {
        file.Append("  {\n");
        Quoted(file, EntryIndent, "type", ContentReadPack.TypeId(type).ToString());
        Quoted(file, EntryIndent, "id", id);
        if (parent is not null)
        {
            Quoted(file, EntryIndent, "parent", parent);
        }
    }

    // A trailing comma on the last entry as on every other, which a def file allows: one shape for every
    // entry, and the reader is exercised on the comma the layout accepts (ContentReadPack).
    private static void End(StringBuilder file) => file.Append("  },\n");

    private static void Change(StringBuilder file, string kind) =>
        file.Append(EntryIndent).Append('"').Append(kind).Append("\": {\n");

    private static void EndChange(StringBuilder file) => file.Append(EntryIndent).Append("},\n");

    private static void Field(StringBuilder file, string indent, string name, long value) =>
        Field(file, indent, name, value.ToString(CultureInfo.InvariantCulture));

    private static void Field(StringBuilder file, string indent, string name, bool value) =>
        Field(file, indent, name, value ? "true" : "false");

    private static void Field(StringBuilder file, string indent, string name, string written) =>
        file.Append(indent).Append('"').Append(name).Append("\": ").Append(written).Append(",\n");

    private static void Quoted(StringBuilder file, string indent, string name, string value) =>
        Field(file, indent, name, string.Concat("\"", value, "\""));

    private static void WholeList(StringBuilder file, string indent, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = draw.Whole().ToString(CultureInfo.InvariantCulture);
        }

        Field(file, indent, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static void StepList(StringBuilder file, string indent, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = draw.Step();
        }

        Field(file, indent, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static void TruthList(StringBuilder file, string indent, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = draw.Truth() ? "true" : "false";
        }

        Field(file, indent, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static void TextList(StringBuilder file, string indent, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = string.Concat("\"", draw.Text(), "\"");
        }

        Field(file, indent, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static void MeasureList(StringBuilder file, string indent, string name, Draw draw)
    {
        var items = new string[ItemsPerList];
        for (var item = 0; item < items.Length; item++)
        {
            items[item] = Measure(draw);
        }

        Field(file, indent, name, string.Concat("[", string.Join(", ", items), "]"));
    }

    private static string Measure(Draw draw) =>
        FormattableString.Invariant($"{{ \"weight\": {draw.Step()}, \"limit\": {draw.Whole()} }}");

    // One field of a nested record and not the other: what a patch and an heir write when they mean to change
    // the limit and leave the weight where it was, which is the merge a record field gets (questions.md, A3).
    private static string Limit(Draw draw) =>
        FormattableString.Invariant($"{{ \"limit\": {draw.Whole()} }}");

    // The generator the def values are drawn from, as content-read's pack draws them: Knuth's MMIX constants
    // for 64 bits, from a fixed seed, whose high bits are the ones worth drawing from (LoadGenerator).
    private sealed class Draw(ulong seed)
    {
        private ulong _state = seed;

        public long Whole() => (long)(Drawn() % 1_000_000);

        public string Step()
        {
            var raw = Drawn() % 1_000_000;
            return FormattableString.Invariant($"{raw / 10_000}.{raw % 10_000:0000}");
        }

        public bool Truth() => (Drawn() & 1) == 0;

        public string Text() => FormattableString.Invariant($"t{Drawn() % 100_000:00000}");

        private ulong Drawn()
        {
            _state = LoadGenerator.Next(_state);
            return _state >> 33;
        }
    }
}
