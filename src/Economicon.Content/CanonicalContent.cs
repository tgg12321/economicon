// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Loaded content written back out as def files in the canonical form: one folder per pack of the load in
/// load order, the defs of a pack in the database's slot order, every field in the order its def type
/// declares it, every number culture-invariant (docs/formats/canonical-def-files.md). The same loaded
/// content gives the same bytes on every machine and in any working directory, which is what makes it the
/// form the content fingerprint is taken over.
/// </summary>
public sealed partial class CanonicalContent
{
    private CanonicalContent(ImmutableArray<CanonicalFile> files, ImmutableArray<CanonicalPack> packs)
    {
        Files = files;
        Packs = packs;
    }

    /// <summary>
    /// The written files in canonical order: each pack of the load in load order, its manifest first and its
    /// defs after it.
    /// </summary>
    public ImmutableArray<CanonicalFile> Files { get; }

    /// <summary>
    /// The packs written, in load order, each with how many defs its folder holds. This is what a tool
    /// reports about a write without reading the files back.
    /// </summary>
    public ImmutableArray<CanonicalPack> Packs { get; }

    /// <summary>
    /// The canonical form of content that has loaded without faults. The packs are needed beside the load
    /// because a pack writes a manifest of its own, which is what makes each written folder a pack again.
    /// </summary>
    public static CanonicalContent Of(ContentLoad load, PackSet packs, DefTypeRegistry defTypes) =>
        Of(load, packs, defTypes, DefsFileByteThreshold);

    internal static CanonicalContent Of(
        ContentLoad load, PackSet packs, DefTypeRegistry defTypes, int defsFileByteThreshold)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(defTypes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(defsFileByteThreshold);
        if (!load.Ok || load.Database is not { } database)
        {
            throw new ArgumentException(
                "Content that did not load has no canonical form; read ContentLoad.Errors first.", nameof(load));
        }

        var options = defTypes.Reading();
        foreach (var (typeId, record) in defTypes.DefTypes)
        {
            if (ReasonItCannotBeWritten(typeId, record, options) is { } reason)
            {
                throw new NotSupportedException(reason);
            }
        }

        var fields = new CanonicalFields(options);
        var bySlot = BySlot(load, database);
        var byPack = ByPack(bySlot);
        var files = ImmutableArray.CreateBuilder<CanonicalFile>(packs.Packs.Length * 2);
        var written = ImmutableArray.CreateBuilder<CanonicalPack>(packs.Packs.Length);
        foreach (var pack in packs.Packs)
        {
            var id = pack.Manifest.Id;
            var defs = byPack.TryGetValue(id, out var held) ? held : [];
            files.Add(new CanonicalFile($"{id}/{PackManifest.FileName}", ManifestText(pack.Manifest)));
            files.AddRange(DefsFiles(id, defs, bySlot, defTypes, fields, defsFileByteThreshold));
            written.Add(new CanonicalPack(id, defs.Count));
        }

        return new CanonicalContent(files.DrainToImmutable(), written.DrainToImmutable());
    }

    /// <summary>
    /// Writes the files under <paramref name="folder"/>, making the folders they need. The paths are
    /// relative, so the bytes are the same wherever the folder is. A pack whose ID is not one plain folder
    /// name is refused before anything is written, so no pack reaches outside <paramref name="folder"/>.
    /// </summary>
    public void WriteTo(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);

        // Every pack first: a refusal halfway through would leave the folder holding part of a write, and a
        // pack reaching outside it would already have written there.
        foreach (var pack in Packs)
        {
            if (ReasonItIsNotAPackFolderName(pack.Id) is { } reason)
            {
                throw new NotSupportedException(reason);
            }
        }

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

    /// <summary>
    /// Why <paramref name="packId"/> cannot be the name of the folder a pack is written into, or null when
    /// it can. A pack ID becomes that folder's name, and a mod chooses its own ID: the ID rule allows '.',
    /// so a pack calling itself <c>..</c> would otherwise be written into the parent of the folder the
    /// caller gave. The writer keeps its own rule here rather than trusting the ID rule, because the two
    /// answer different questions and the cost of them drifting apart is a write outside the folder asked
    /// for. Separators and drives cannot reach a manifest today; they are refused the same way so the
    /// answer does not depend on what the ID rule happens to allow or on which machine is writing.
    /// </summary>
    internal static string? ReasonItIsNotAPackFolderName(string packId)
    {
        ArgumentNullException.ThrowIfNull(packId);

        // The separators and the drive marker of both families, not the running machine's: the same content
        // is refused on every machine rather than written on one and refused on another.
        if (packId is "" or "." or ".." || packId.AsSpan().IndexOfAny('/', '\\', ':') >= 0)
        {
            return $"Pack '{packId}' cannot be written: a pack is written into a folder of its own, "
                + "so its ID must be one plain folder name.";
        }

        return null;
    }

    /// <summary>
    /// Why a def type cannot be written in the canonical form, or null when every field it declares has a
    /// form. The registry refuses such a def type when it is registered, so no pack reaches this; the writer
    /// keeps its own list of what it can write so the two cannot drift apart unnoticed, and names the def
    /// type, the field and the kind rather than writing a value the loader could not read back.
    /// </summary>
    internal static string? ReasonItCannotBeWritten(
        NamespacedId typeId, Type record, JsonSerializerOptions options) =>
        ReasonAFieldCannotBeWritten(typeId, record, options, [record], string.Empty);

    private static string? ReasonAFieldCannotBeWritten(
        NamespacedId typeId, Type record, JsonSerializerOptions options, List<Type> inside, string path)
    {
        foreach (var property in options.GetTypeInfo(record).Properties)
        {
            var field = path.Length == 0 ? property.Name : $"{path}.{property.Name}";
            if (ReasonAFieldTypeCannotBeWritten(typeId, property.PropertyType, options, inside, field)
                is { } reason)
            {
                return reason;
            }
        }

        return null;
    }

    private static string? ReasonAFieldTypeCannotBeWritten(
        NamespacedId typeId, Type fieldType, JsonSerializerOptions options, List<Type> inside, string field)
    {
        var kind = DefFieldType.Of(fieldType, options);
        switch (kind.Kind)
        {
            case DefFieldKind.List:
                return ReasonAFieldTypeCannotBeWritten(typeId, kind.Element!, options, inside, $"{field}[]");
            // A record already being walked is one the registry refuses outright, so the walk stops rather
            // than following it round for ever.
            case DefFieldKind.Record when !inside.Contains(fieldType):
                inside.Add(fieldType);
                var reason = ReasonAFieldCannotBeWritten(typeId, fieldType, options, inside, field);
                inside.Remove(fieldType);
                return reason;
            case DefFieldKind.Unsupported:
                return $"The def type '{typeId}' cannot be written in the canonical form: its field "
                    + $"'{field}' is of type {fieldType}, which is of a kind the form has no text for "
                    + "(unsupported). A field holds a whole number, a Fixed64, true or false, text, a "
                    + "reference, a rule, a modifier, an effect, a list of those, or a nested record of those.";
            default:
                return null;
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

        if (manifest.Assemblies.Length > 0)
        {
            WriteAssemblies(text, manifest.Assemblies);
        }

        text.EndObject();
        return text.Done();
    }

    // In the order the manifest named them, which is the order they load in: sorting them here would write a
    // pack back with a different load order than the one it ran under.
    private static void WriteAssemblies(CanonicalText text, ImmutableArray<PackAssembly> assemblies)
    {
        text.Name(PackManifest.AssembliesField);
        text.StartArray();
        foreach (var assembly in assemblies)
        {
            text.StartObject();
            text.Name(PackManifest.PathField);
            text.Text(assembly.Path);
            text.Name(PackManifest.RunsField);
            text.Text(PackManifest.NameOf(assembly.Runs));
            text.EndObject();
        }

        text.EndArray();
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

    // One def: what type it is, what it is called, and then its own fields. Its parent is not written -
    // inheritance is resolved by now, so what is written is the def the sim sees.
    private static void WriteDef(
        CanonicalText text, BoundDef def, BoundDef[] bySlot, DefTypeRegistry defTypes, CanonicalFields fields)
    {
        text.StartObject();
        text.Name(ReservedFieldNames.Type);
        text.Text(def.TypeId.ToString());
        text.Name(ReservedFieldNames.Id);
        text.Text(def.Id.ToString());
        WriteFields(text, fields.Of(defTypes.RecordOf(def.TypeId)), def.Value, bySlot, fields);
        text.EndObject();
    }

    // The fields of a record in the order its type declares them, which is an order no file decides: two
    // defs of one def type write their fields alike however their files were written (DefPrinter).
    private static void WriteFields(
        CanonicalText text, CanonicalField[] record, object holder, BoundDef[] bySlot, CanonicalFields fields)
    {
        foreach (var field in record)
        {
            // A field with nothing in it is a field no file wrote, and the canonical form leaves it out,
            // because leaving it out is what gave it nothing.
            if (field.Get(holder) is not { } value)
            {
                continue;
            }

            text.Name(field.Name);
            WriteValue(text, field.Kind, field.Held, value, bySlot, fields);
        }
    }

    private static void WriteValue(
        CanonicalText text,
        DefFieldType kind,
        Type held,
        object value,
        BoundDef[] bySlot,
        CanonicalFields fields)
    {
        switch (kind.Kind)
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
                WriteList(text, kind.Element!, value, bySlot, fields);
                return;
            case DefFieldKind.Record or DefFieldKind.Modifier or DefFieldKind.Effect:
                text.StartObject();
                WriteFields(text, fields.Of(held), value, bySlot, fields);
                text.EndObject();
                return;
            default:
                // Of refuses a def type holding a kind with no form before a byte is written, so a value of
                // one cannot arrive here; this arm keeps a kind added later from being written as an object.
                throw new NotSupportedException(
                    $"A field of type {held} is of a kind the canonical form has no text for ({kind.Kind}).");
        }
    }

    // A list keeps the order its file wrote: the items of a list are content, and nothing about them is
    // unordered, so there is nothing here to put in an order of our own.
    private static void WriteList(
        CanonicalText text, Type element, object written, BoundDef[] bySlot, CanonicalFields fields)
    {
        var kind = fields.KindOf(element);
        text.StartArray();
        foreach (var item in (IEnumerable)written)
        {
            if (item is { } held)
            {
                WriteValue(text, kind, element, held, bySlot, fields);
            }
            else
            {
                text.Nothing();
            }
        }

        text.EndArray();
    }
}
