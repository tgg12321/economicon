// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections;
using System.Collections.Immutable;
using System.Text;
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

    private CanonicalContent(ImmutableArray<CanonicalFile> files) => Files = files;

    /// <summary>
    /// The written files in canonical order: each pack of the load in load order, its manifest first and its
    /// defs after it.
    /// </summary>
    public ImmutableArray<CanonicalFile> Files { get; }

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
        var text = new CanonicalText();
        text.StartObject();
        text.Name(PackManifest.IdField);
        text.Text(manifest.Id);
        text.Name(PackManifest.VersionField);
        text.Text(manifest.Version.ToString());
        text.Name(PackManifest.GameVersionsField);
        text.Text(manifest.GameVersions.ToString());
        if (manifest.Dependencies.Length > 0)
        {
            WriteDependencies(text, manifest.Dependencies);
        }

        // Left out when false, which is what leaving it out means: a pack says only what it is.
        if (manifest.CarriesCode)
        {
            text.Name(PackManifest.CarriesCodeField);
            text.Truth(true);
        }

        text.EndObject();
        return text.Done();
    }

    private static void WriteDependencies(CanonicalText text, ImmutableArray<PackDependency> dependencies)
    {
        text.Name(PackManifest.DependenciesField);
        text.StartArray();
        foreach (var dependency in dependencies)
        {
            // An entry that needs any version of the other pack is its ID alone, which is the form a
            // manifest reads it back as.
            if (dependency.Versions is not { } versions)
            {
                text.Text(dependency.Id);
                continue;
            }

            text.StartObject();
            text.Name(PackManifest.IdField);
            text.Text(dependency.Id);
            text.Name(PackManifest.VersionsField);
            text.Text(versions.ToString());
            text.EndObject();
        }

        text.EndArray();
    }

    private static string DefsText(
        List<BoundDef> defs, BoundDef[] bySlot, DefTypeRegistry defTypes, JsonSerializerOptions options)
    {
        var text = new CanonicalText();
        text.StartArray();
        foreach (var def in defs)
        {
            WriteDef(text, def, bySlot, defTypes, options);
        }

        text.EndArray();
        return text.Done();
    }

    // One def: what type it is, what it is called, and then its own fields. Its parent is not written -
    // inheritance is resolved by now, so what is written is the def the sim sees.
    private static void WriteDef(
        CanonicalText text,
        BoundDef def,
        BoundDef[] bySlot,
        DefTypeRegistry defTypes,
        JsonSerializerOptions options)
    {
        text.StartObject();
        text.Name(ReservedFieldNames.Type);
        text.Text(def.TypeId.ToString());
        text.Name(ReservedFieldNames.Id);
        text.Text(def.Id.ToString());
        WriteFields(text, options.GetTypeInfo(defTypes.RecordOf(def.TypeId)), def.Value, bySlot, options);
        text.EndObject();
    }

    // The fields of a record in the order its type declares them, which is an order no file decides: two
    // defs of one def type write their fields alike however their files were written (DefPrinter).
    private static void WriteFields(
        CanonicalText text, JsonTypeInfo record, object holder, BoundDef[] bySlot, JsonSerializerOptions options)
    {
        foreach (var property in record.Properties)
        {
            // A field with nothing in it is a field no file wrote, and the canonical form leaves it out,
            // because leaving it out is what gave it nothing.
            if (property.Get!(holder) is not { } value)
            {
                continue;
            }

            text.Name(property.Name);
            WriteValue(
                text, DefFieldType.Of(property.PropertyType, options), property.PropertyType, value, bySlot,
                options);
        }
    }

    private static void WriteValue(
        CanonicalText text,
        DefFieldType field,
        Type held,
        object value,
        BoundDef[] bySlot,
        JsonSerializerOptions options)
    {
        switch (field.Kind)
        {
            case DefFieldKind.Whole:
                text.Whole((long)value);
                return;
            case DefFieldKind.Step:
                text.Step((Fixed64)value);
                return;
            case DefFieldKind.Truth:
                text.Truth((bool)value);
                return;
            case DefFieldKind.Text:
                text.Text((string)value);
                return;
            case DefFieldKind.Reference:
                // A dense ID means nothing outside the run that assigned it, so a reference is written as the
                // name of the def it points at, read back out of the slots it was resolved against.
                text.Text(bySlot[((ContentRef)value).DenseId].Id.ToString());
                return;
            case DefFieldKind.Rule:
                text.Text(((WrittenRule)value).Text);
                return;
            case DefFieldKind.List:
                WriteList(text, field.Element!, value, bySlot, options);
                return;
            default:
                text.StartObject();
                WriteFields(text, options.GetTypeInfo(held), value, bySlot, options);
                text.EndObject();
                return;
        }
    }

    // A list keeps the order its file wrote: the items of a list are content, and nothing about them is
    // unordered, so there is nothing here to put in an order of our own.
    private static void WriteList(
        CanonicalText text, Type element, object written, BoundDef[] bySlot, JsonSerializerOptions options)
    {
        var field = DefFieldType.Of(element, options);
        text.StartArray();
        foreach (var item in (IEnumerable)written)
        {
            if (item is { } held)
            {
                WriteValue(text, field, element, held, bySlot, options);
            }
            else
            {
                text.Nothing();
            }
        }

        text.EndArray();
    }
}
