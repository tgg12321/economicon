// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections;
using System.Collections.Immutable;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Loaded content written back out as def files in the canonical form: one folder per pack of the load in
/// load order, the defs of a pack in the database's slot order, every field in the order its def type
/// declares it, every number culture-invariant (docs/formats/canonical-def-files.md). The same loaded
/// content gives the same bytes on every machine and in any working directory, which is what makes it the
/// form the content fingerprint is taken over.
/// </summary>
public sealed class CanonicalContent
{
    /// <summary>The one def file a pack is written as, holding that pack's defs in slot order.</summary>
    private const string DefsFile = "defs/defs.json";

    // Indented and one field to a line so a person can read and diff a written pack, with the line end and
    // the indent said outright: System.Text.Json's own default line end is the machine's (JsonWriterOptions
    // .NewLine), which would give different bytes on Windows and on Linux. The relaxed encoder escapes only
    // what JSON must escape, so text reads as itself.
    private CanonicalContent(ImmutableArray<CanonicalFile> files) => Files = files;

    /// <summary>
    /// The written files in canonical order: each pack of the load in load order, its manifest first and its
    /// defs after it.
    /// </summary>
    public ImmutableArray<CanonicalFile> Files { get; }

    // Indented and one field to a line so a person can read and diff a written pack, with the line end and
    // the indent said outright: System.Text.Json's own default line end is the machine's
    // (JsonWriterOptions.NewLine), which would give different bytes on Windows and on Linux. The relaxed
    // encoder escapes only what JSON must escape, so text reads as itself.
    private static JsonWriterOptions Layout => new()
    {
        Indented = true,
        IndentCharacter = ' ',
        IndentSize = 2,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// The canonical form of content that has loaded without faults. The packs are needed beside the load
    /// because a pack writes a manifest of its own, which is what makes each written folder a pack again.
    /// </summary>
    public static CanonicalContent Of(ContentLoad load, PackSet packs, DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(defTypes);
        if (!load.Ok || load.Database is not { } database)
        {
            throw new ArgumentException(
                "Content that did not load has no canonical form; read ContentLoad.Errors first.", nameof(load));
        }

        var bySlot = BySlot(load, database);
        var byPack = ByPack(bySlot);
        var options = defTypes.Reading();
        var files = ImmutableArray.CreateBuilder<CanonicalFile>(packs.Packs.Length * 2);
        foreach (var pack in packs.Packs)
        {
            var id = pack.Manifest.Id;
            files.Add(new CanonicalFile($"{id}/{PackManifest.FileName}", ManifestText(pack.Manifest)));
            files.Add(new CanonicalFile(
                $"{id}/{DefsFile}",
                DefsText(byPack.TryGetValue(id, out var defs) ? defs : [], bySlot, defTypes, options)));
        }

        return new CanonicalContent(files.DrainToImmutable());
    }

    /// <summary>
    /// Writes the files under <paramref name="folder"/>, making the folders they need. The paths are
    /// relative, so the bytes are the same wherever the folder is.
    /// </summary>
    public void WriteTo(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);

        // No byte order mark: the bytes of a file are what the fingerprint is taken over, and a mark would
        // make the same content hash differently depending on who wrote the file.
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        foreach (var file in Files)
        {
            var path = Path.Combine(folder, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Text, utf8);
        }
    }

    // The defs of the load at their slots. The load lists one def per slot - the one that survived every
    // replacement - so this fills every slot, and it is what turns a reference's dense ID back into a name.
    private static BoundDef[] BySlot(ContentLoad load, DefDatabase database)
    {
        var bySlot = new BoundDef[database.Count];
        foreach (var def in load.Defs)
        {
            if (database.TryGetSlot(def.Id, out var slot))
            {
                bySlot[slot] = def;
            }
        }

        return bySlot;
    }

    // Each pack's defs in slot order, gathered in one pass so writing a pack never walks every def again. A
    // def belongs to the pack of the file that declared it and not to the pack its own ID names: that is the
    // pack the slots were grouped by (DefSlots), so a written pack reloads to the same slots it came from.
    private static Dictionary<string, List<BoundDef>> ByPack(BoundDef[] bySlot)
    {
        var byPack = new Dictionary<string, List<BoundDef>>(StringComparer.Ordinal);
        foreach (var def in bySlot)
        {
            if (!byPack.TryGetValue(def.Where.Pack, out var defs))
            {
                defs = [];
                byPack.Add(def.Where.Pack, defs);
            }

            defs.Add(def);
        }

        return byPack;
    }

    private static string ManifestText(PackManifest manifest)
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(bytes, Layout))
        {
            writer.WriteStartObject();
            writer.WriteString(PackManifest.IdField, manifest.Id);
            writer.WriteString(PackManifest.VersionField, manifest.Version.ToString());
            writer.WriteString(PackManifest.GameVersionsField, manifest.GameVersions.ToString());
            if (manifest.Dependencies.Length > 0)
            {
                WriteDependencies(writer, manifest.Dependencies);
            }

            // Left out when false, which is what leaving it out means: a pack says only what it is.
            if (manifest.CarriesCode)
            {
                writer.WriteBoolean(PackManifest.CarriesCodeField, true);
            }

            writer.WriteEndObject();
        }

        return TextOf(bytes);
    }

    private static void WriteDependencies(Utf8JsonWriter writer, ImmutableArray<PackDependency> dependencies)
    {
        writer.WriteStartArray(PackManifest.DependenciesField);
        foreach (var dependency in dependencies)
        {
            // An entry that needs any version of the other pack is its ID alone, which is the form a
            // manifest reads it back as.
            if (dependency.Versions is not { } versions)
            {
                writer.WriteStringValue(dependency.Id);
                continue;
            }

            writer.WriteStartObject();
            writer.WriteString(PackManifest.IdField, dependency.Id);
            writer.WriteString(PackManifest.VersionsField, versions.ToString());
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static string DefsText(
        List<BoundDef> defs, BoundDef[] bySlot, DefTypeRegistry defTypes, JsonSerializerOptions options)
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(bytes, Layout))
        {
            writer.WriteStartArray();
            foreach (var def in defs)
            {
                WriteDef(writer, def, bySlot, defTypes, options);
            }

            writer.WriteEndArray();
        }

        return TextOf(bytes);
    }

    // One def: what type it is, what it is called, and then its own fields. Its parent is not written -
    // inheritance is resolved by now, so what is written is the def the sim sees.
    private static void WriteDef(
        Utf8JsonWriter writer,
        BoundDef def,
        BoundDef[] bySlot,
        DefTypeRegistry defTypes,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString(ReservedFieldNames.Type, def.TypeId.ToString());
        writer.WriteString(ReservedFieldNames.Id, def.Id.ToString());
        WriteFields(writer, options.GetTypeInfo(defTypes.RecordOf(def.TypeId)), def.Value, bySlot, options);
        writer.WriteEndObject();
    }

    // The fields of a record in the order its type declares them, which is an order no file decides: two
    // defs of one def type write their fields alike however their files were written (DefPrinter).
    private static void WriteFields(
        Utf8JsonWriter writer, JsonTypeInfo record, object holder, BoundDef[] bySlot, JsonSerializerOptions options)
    {
        foreach (var property in record.Properties)
        {
            // A field with nothing in it is a field no file wrote, and the canonical form leaves it out,
            // because leaving it out is what gave it nothing.
            if (property.Get!(holder) is not { } value)
            {
                continue;
            }

            writer.WritePropertyName(property.Name);
            WriteValue(
                writer, DefFieldType.Of(property.PropertyType, options), property.PropertyType, value, bySlot,
                options);
        }
    }

    private static void WriteValue(
        Utf8JsonWriter writer,
        DefFieldType field,
        Type held,
        object value,
        BoundDef[] bySlot,
        JsonSerializerOptions options)
    {
        switch (field.Kind)
        {
            case DefFieldKind.Whole:
                writer.WriteNumberValue((long)value);
                return;
            case DefFieldKind.Step:
                writer.WriteRawValue(StepText((Fixed64)value), skipInputValidation: true);
                return;
            case DefFieldKind.Truth:
                writer.WriteBooleanValue((bool)value);
                return;
            case DefFieldKind.Text:
                writer.WriteStringValue((string)value);
                return;
            case DefFieldKind.Reference:
                writer.WriteStringValue(bySlot[((ContentRef)value).DenseId].Id.ToString());
                return;
            case DefFieldKind.Rule:
                writer.WriteStringValue(((WrittenRule)value).Text);
                return;
            case DefFieldKind.List:
                WriteList(writer, field.Element!, value, bySlot, options);
                return;
            default:
                writer.WriteStartObject();
                WriteFields(writer, options.GetTypeInfo(held), value, bySlot, options);
                writer.WriteEndObject();
                return;
        }
    }

    // A list keeps the order its file wrote: the items of a list are content, and nothing about them is
    // unordered, so there is nothing here to put in an order of our own.
    private static void WriteList(
        Utf8JsonWriter writer, Type element, object written, BoundDef[] bySlot, JsonSerializerOptions options)
    {
        var field = DefFieldType.Of(element, options);
        writer.WriteStartArray();
        foreach (var item in (IEnumerable)written)
        {
            if (item is { } held)
            {
                WriteValue(writer, field, element, held, bySlot, options);
            }
            else
            {
                writer.WriteNullValue();
            }
        }

        writer.WriteEndArray();
    }

    /// <summary>
    /// A <see cref="Fixed64"/> as the shortest decimal text that reads back as the same value.
    /// <see cref="Fixed64.ToString()"/> writes ten decimal places, the fewest that give each of its values
    /// its own text, and <see cref="NumberText"/> reads back exactly what it writes
    /// (work/m1-fixed-math/questions.md, A30), so dropping the zeros a reader would supply anyway loses
    /// nothing and writes the number the way a person writes it by hand.
    /// </summary>
    private static string StepText(Fixed64 value)
    {
        var trimmed = value.ToString().TrimEnd('0');
        return trimmed[^1] == '.' ? trimmed[..^1] : trimmed;
    }

    // Every file ends with a line end, so a written pack is a text file like the hand-written one it stands
    // for, and appending to it never joins two lines.
    private static string TextOf(ArrayBufferWriter<byte> bytes) =>
        string.Concat(Encoding.UTF8.GetString(bytes.WrittenSpan), "\n");
}
