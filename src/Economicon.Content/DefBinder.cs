// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Binds one def of the position tree to an immutable instance of its def type, through System.Text.Json's
/// source generation and with no reflection.
/// </summary>
/// <remarks>
/// Two halves, for the reason in work/m3-defs-binding/progress.md (T3). The generated metadata says what
/// fields the def type has, which are required and what each one holds, so the written fields are checked
/// against it field by field: every fault is reported with the pack, file and line of the value it is about,
/// and one faulty field never hides the next. Only a def with no faults is then handed to the generated
/// deserializer, which is the one thing that can build an immutable record - the generated setter of an
/// init-only property throws by design - so a half-built def never exists and no fault can follow from
/// another.
/// <para>
/// The second half runs once the whole load has been read, not once per def: a reference field holds the
/// dense ID of the def it names, and what dense ID a name has is settled only when every pack has declared
/// everything it declares. So <see cref="Check"/> keeps each sound def as the bytes it wrote, and
/// <see cref="Bind"/> builds them all against the slots of the finished load (progress.md, T7).
/// </para>
/// </remarks>
internal sealed class DefBinder : IDisposable
{
    // One def of the content-read shape is about 300 bytes on the hand-off; the buffer grows to the largest
    // def a pack holds and is then reused for every def after it.
    private const int InitialHandOffBytes = 1024;

    /// <summary>
    /// How the hand-off is written. Nothing checks the shape of what the walk writes, because the walk is
    /// what checks it: it writes a value only for a field its def type has, in the kind that field holds,
    /// and stops writing at the first fault. Letting the writer check as well cost 3 ms of the
    /// <c>content-read</c> load for a second opinion on a tree that had already been checked
    /// (work/m3-defs-binding/progress.md, T10).
    /// </summary>
    internal static JsonWriterOptions HandOffWriting() => new() { SkipValidation = true };

    // What a def type needs, worked out once for the load: the metadata the compiler wrote for its record
    // type, and the first of the places its fields are reported under. Asking the options for a def type's
    // metadata once per def, and building the places again for every def, is work a pack of 20,000 defs
    // pays 20,000 times over for an answer that never changes (progress.md, T10).
    private readonly Dictionary<NamespacedId, DefKind> _defTypes = [];

    // The same def types in registration order, to look one up by the bytes a def file names it with: a
    // registered type ID is a well-formed ID already, so a def of a type the load knows costs neither a
    // string nor an ID of its own (progress.md, T10). A load knows a handful of def types, so looking
    // through them costs less than the string a dictionary of them would need.
    private readonly List<DefKind> _inOrder = [];
    private readonly ArrayBufferWriter<byte> _handOff = new(InitialHandOffBytes);

    // The generated metadata of the registry's def types, kept to build the second half's options: those
    // resolve a reference through the slots of this load, which the first half cannot know yet.
    private readonly IJsonTypeInfoResolver _metadata;

    // One writer and one walk for every def of a load, reset between defs rather than made again. A pack of
    // 20,000 defs is 20,000 of each otherwise, and what they allocate is what the content-read scenario
    // measured as the larger half of its time (work/m3-defs-binding/progress.md, T9).
    private readonly Utf8JsonWriter _writer;
    private readonly DefBinding _binding;

    /// <summary>
    /// A binder over the def types of one registry, created by <see cref="DefTypeRegistry.Binder"/>: the
    /// options carry the generated metadata of those types and nothing else, so nothing but a registered def
    /// type can be bound and no contract is ever collected by reflection.
    /// </summary>
    // defTypes comes in registration order, so what a binder learns does not depend on a hash table.
    internal DefBinder(IJsonTypeInfoResolver metadata, List<(NamespacedId TypeId, Type Record)> defTypes)
    {
        _metadata = metadata;
        var options = DefTypeRegistry.ReadWith(metadata);
        _writer = new Utf8JsonWriter(_handOff, HandOffWriting());
        _binding = new DefBinding(options, _writer);
        foreach (var (typeId, record) in defTypes)
        {
            var kind = new DefKind(
                typeId, Encoding.UTF8.GetBytes(typeId.ToString()), record, options.GetTypeInfo(record),
                new DefBinding.FieldPath(string.Empty));
            _defTypes.Add(typeId, kind);
            _inOrder.Add(kind);
        }
    }

    /// <summary>Gives back what the writer of the hand-off holds. One binder is one load.</summary>
    public void Dispose() => _writer.Dispose();

    /// <summary>
    /// The type ID a def file wrote in its type field, when a def type is registered under it. False for
    /// anything else, whether it is an ID at all or not: the caller says what is wrong with it, which is
    /// the one place a def type's name has to become a string.
    /// </summary>
    public bool TryTypeNamed(ReadOnlySpan<byte> written, out NamespacedId typeId)
    {
        foreach (var kind in _inOrder)
        {
            if (written.SequenceEqual(kind.Written))
            {
                typeId = kind.TypeId;
                return true;
            }
        }

        typeId = default;
        return false;
    }

    /// <summary>Use the same ID for a declaration and the references and operations naming it.</summary>
    public NamespacedId Share(string text) => _binding.Share(text);

    /// <summary>Release the first pass's name index before building the operation index.</summary>
    public void ReleaseNames() => _binding.ReleaseNames();

    /// <summary>Whether a def type is registered under this type ID, which a def file may name anything in.</summary>
    public bool Knows(NamespacedId typeId) => _defTypes.ContainsKey(typeId);

    /// <summary>
    /// The def's written fields checked against the record type registered for <paramref name="typeId"/>,
    /// kept for <see cref="Bind"/>, or null when it has a fault. Every fault found is added to
    /// <paramref name="faults"/>, by the line it is at and then by the field path.
    /// </summary>
    /// <exception cref="ArgumentException">No def type is registered under that type ID.</exception>
    public CheckedDef? Check(
        NamespacedId typeId, NamespacedId id, WrittenFields def, ICollection<ContentError> faults) =>
        Sound(typeId, id, def, ContentStage.Binding, faults);

    /// <summary>
    /// The own fields of a def that names a parent, checked against its def type and kept for nothing: a
    /// field it leaves out may come from its parent, so no required field is judged here and its resolved
    /// form is what is checked and kept (<see cref="DefParents"/>).
    /// </summary>
    /// <exception cref="ArgumentException">No def type is registered under that type ID.</exception>
    public void CheckOwnFields(
        NamespacedId typeId, NamespacedId id, WrittenFields def, ICollection<ContentError> faults) =>
        Checked(typeId, id, def, ContentStage.Binding, requiredFields: false, faults, out _);

    /// <summary>
    /// A def's resolved form checked and kept for <see cref="Bind"/>: what it inherited and what a later pack
    /// changed, written over one another, with every required field judged on the whole of it and its faults
    /// the resolving stage's.
    /// </summary>
    /// <exception cref="ArgumentException">No def type is registered under that type ID.</exception>
    public CheckedDef? CheckResolved(
        NamespacedId typeId, NamespacedId id, WrittenFields resolved, ICollection<ContentError> faults) =>
        Sound(typeId, id, resolved, ContentStage.Resolving, faults);

    /// <summary>
    /// The checked defs built as immutable records, in the order they were checked, with every reference
    /// field holding the dense ID <paramref name="slots"/> gives the def it names.
    /// </summary>
    public ImmutableArray<BoundDef> Bind(IReadOnlyList<CheckedDef> defs, DefSlots slots)
    {
        // One set of options for the whole second half: the converter that turns a pack:name into a dense ID
        // closes over these slots, and the generated metadata is read through them once per def type.
        var reading = DefTypeRegistry.ReadWith(_metadata, slots);
        var records = new Dictionary<NamespacedId, JsonTypeInfo>(_defTypes.Count);
        foreach (var kind in _inOrder)
        {
            records.Add(kind.TypeId, reading.GetTypeInfo(kind.RecordType));
        }

        var bound = ImmutableArray.CreateBuilder<BoundDef>(defs.Count);
        foreach (var def in defs)
        {
            var reader = new Utf8JsonReader(def.Written);
            bound.Add(new BoundDef(
                def.TypeId,
                def.Id,
                def.Where,
                JsonSerializer.Deserialize(ref reader, records[def.TypeId])!,
                def.Fields,
                def.References));
        }

        return bound.MoveToImmutable();
    }

    // Checked and then kept: only a def the walk found nothing wrong with is ever handed to the deserializer
    // in the second half, so a half-built def never exists.
    private CheckedDef? Sound(
        NamespacedId typeId,
        NamespacedId id,
        WrittenFields def,
        ContentStage stage,
        ICollection<ContentError> faults)
    {
        if (!Checked(typeId, id, def, stage, requiredFields: true, faults, out _))
        {
            return null;
        }

        _writer.Flush();

        // A copy per def, because the one buffer cannot be rewound over a def that faulted after writing
        // part of itself. It is about 300 bytes a def, held for the length of a load and not of a tick.
        return new CheckedDef(
            typeId, id, def.Where, _handOff.WrittenSpan.ToArray(), _binding.Positions(def.Where), _binding.References);
    }

    // Whether the walk found nothing wrong, with what every fault it found added to faults. The hand-off
    // the walk wrote is left for the caller to keep, and is thrown away by the next walk.
    private bool Checked(
        NamespacedId typeId,
        NamespacedId id,
        WrittenFields def,
        ContentStage stage,
        bool requiredFields,
        ICollection<ContentError> faults,
        out DefKind kind)
    {
        if (!_defTypes.TryGetValue(typeId, out kind))
        {
            throw new ArgumentException($"No def type '{typeId}' is registered.", nameof(typeId));
        }

        _handOff.ResetWrittenCount();
        _writer.Reset(_handOff);
        _binding.StartOver(typeId, id, stage, requiredFields);
        _binding.Check(kind.Record, def, kind.Fields);
        if (_binding.IsClean)
        {
            return true;
        }

        foreach (var fault in _binding.Faults())
        {
            faults.Add(fault);
        }

        return false;
    }

    // One registered def type: its ID and the bytes a def file names it with, the metadata its record binds
    // through, and the place its own fields hang under, which is where every path of a def of it is kept.
    private readonly record struct DefKind(
        NamespacedId TypeId,
        byte[] Written,
        Type RecordType,
        JsonTypeInfo Record,
        DefBinding.FieldPath Fields);
}
