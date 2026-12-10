// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Every def of a pack set, read and bound to the record types the def types were registered with: the one
/// call a game makes after its packs are open, and the one a mod's defs go through as well (design principle
/// 3). A fault in one def or one file stops neither the rest of the file nor the pack's other files, so one
/// run tells a modder everything that is wrong (design section 7).
/// </summary>
public sealed class DefSet
{
    /// <summary>
    /// The folder a pack's def files live in. A pack's other files - text, layouts, art - are read by
    /// whatever owns them, so def loading reads only what is under here.
    /// </summary>
    public const string Folder = "defs/";

    private const string FileSuffix = ".json";

    private DefSet(ImmutableArray<BoundDef> defs, ImmutableArray<ContentError> errors)
    {
        Defs = defs;
        Errors = errors;
    }

    /// <summary>
    /// Every def that bound, in the order they were read: pack by pack in load order, file by file, and
    /// def by def down each file.
    /// </summary>
    public ImmutableArray<BoundDef> Defs { get; }

    /// <summary>
    /// Every fault, in the order they were found, which is that same order: pack, file, def, field. A def
    /// with a fault is not in <see cref="Defs"/> at all.
    /// </summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>Whether every def of every pack could be read and bound.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Reads and binds the defs of a pack set.
    /// </summary>
    /// <param name="files">
    /// The pack set's files, every pack's in load order: a def in a later pack overrides by ID rather than
    /// by path, so every pack's def files are read and not only the latest at each path.
    /// </param>
    /// <param name="defTypes">The def types this load knows, as the engine, a sample pack and a mod registered them.</param>
    public static DefSet Of(ContentLookup files, DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(defTypes);

        var binder = defTypes.Binder();
        var defs = ImmutableArray.CreateBuilder<BoundDef>();
        var faults = ImmutableArray.CreateBuilder<ContentError>();
        foreach (var file in files.Files)
        {
            if (!IsADefFile(file.Path))
            {
                continue;
            }

            var (bytes, cannotRead) = file.Read();
            if (cannotRead is not null)
            {
                faults.Add(FoundHere(cannotRead));
                continue;
            }

            var (read, broken) = ContentReader.Read(file.Pack.Pack, file.Path, bytes);
            if (broken is not null)
            {
                // The one fault that stopped the read, and nothing after it: a file nobody can parse has no
                // defs to report anything else about, and the pack's other files are still read.
                faults.Add(FoundHere(broken));
                continue;
            }

            Read(read!, binder, defs, faults);
        }

        return new DefSet(defs.DrainToImmutable(), faults.DrainToImmutable());
    }

    private static bool IsADefFile(string path)
        => path.StartsWith(Folder, StringComparison.Ordinal)
        && path.EndsWith(FileSuffix, StringComparison.Ordinal);

    /// <summary>The defs of one file: a list of records, each naming its def type and its own ID.</summary>
    private static void Read(
        ContentFile file,
        DefBinder binder,
        ImmutableArray<BoundDef>.Builder defs,
        ImmutableArray<ContentError>.Builder faults)
    {
        var all = file.Root;
        if (all.Kind != ContentValueKind.Array)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, all.Where,
                "a def file holds a list of defs, in square brackets", []));
            return;
        }

        for (var at = 0; at < all.ChildCount; at++)
        {
            var written = all.Child(at);
            if (written.Kind != ContentValueKind.Record)
            {
                faults.Add(Fault(ContentErrorKind.WrongFieldType, written.Where,
                    "a def is a record of fields, in braces", []));
                continue;
            }

            Bind(written, binder, defs, faults);
        }
    }

    private static void Bind(
        ContentValue written,
        DefBinder binder,
        ImmutableArray<BoundDef>.Builder defs,
        ImmutableArray<ContentError>.Builder faults)
    {
        // Without a def type nothing about the def can be checked, so neither its ID nor its fields are
        // reported as well: an error of one of these is never the cause of another.
        if (NamedBy(written, ReservedFieldNames.Type, [], faults) is not { } typeId)
        {
            return;
        }

        if (!binder.Knows(typeId))
        {
            faults.Add(Fault(
                ContentErrorKind.UnknownDefType,
                Named(written, ReservedFieldNames.Type).Child(0).Where,
                $"no def type '{typeId}' is registered, so nothing says what fields a def of it has",
                [typeId.ToString()]));
            return;
        }

        if (NamedBy(written, ReservedFieldNames.Id, [typeId.ToString()], faults) is not { } id)
        {
            return;
        }

        var bound = binder.Bind(typeId, id, new WrittenFields(written), faults);
        if (bound is not null)
        {
            defs.Add(bound);
        }
    }

    /// <summary>
    /// The ID a def writes in one of the two fields the loader reads off every def, or null when it is not
    /// there or is not an ID.
    /// </summary>
    private static NamespacedId? NamedBy(
        ContentValue written, string field, ImmutableArray<string> ids, ImmutableArray<ContentError>.Builder faults)
    {
        var member = Named(written, field);
        if (member.Kind != ContentValueKind.Member)
        {
            faults.Add(Fault(ContentErrorKind.MissingField, written.Where,
                $"every def says what it is in a '{field}' field, and this one has none", [.. ids, field]));
            return null;
        }

        var value = member.Child(0);
        if (value.Kind != ContentValueKind.Text)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"the '{field}' of a def is text of the form 'pack:name'", [.. ids, field]));
            return null;
        }

        var text = value.Text;
        if (NamespacedId.ReasonItIsNotAnId(text) is { } reason)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"'{text}' is not a name of the form 'pack:name': {reason}", [.. ids, field]));
            return null;
        }

        return new NamespacedId(text);
    }

    private static ContentValue Named(ContentValue written, string field)
    {
        for (var at = 0; at < written.ChildCount; at++)
        {
            var member = written.Child(at);
            if (string.Equals(member.Text, field, StringComparison.Ordinal))
            {
                return member;
            }
        }

        return default;
    }

    private static ContentError Fault(
        ContentErrorKind kind, ContentLocation where, string message, ImmutableArray<string> ids) =>
        new(kind, ContentStage.Binding, where, message) { Ids = ids };

    /// <summary>
    /// A fault the file reader found, told as this stage's: a def file's bytes and its JSON are read here,
    /// on behalf of the defs, and not when the pack was opened, so a run reports one stage's faults and not
    /// two stages' at once.
    /// </summary>
    private static ContentError FoundHere(ContentError fault) => fault with { Stage = ContentStage.Binding };
}
