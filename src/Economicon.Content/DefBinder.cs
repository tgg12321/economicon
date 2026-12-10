// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text.Json;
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
/// </remarks>
internal sealed class DefBinder : IDisposable
{
    // One def of the content-read shape is about 300 bytes on the hand-off; the buffer grows to the largest
    // def a pack holds and is then reused for every def after it.
    private const int InitialHandOffBytes = 1024;

    private readonly JsonSerializerOptions _options;
    private readonly Dictionary<NamespacedId, Type> _defTypes;
    private readonly ArrayBufferWriter<byte> _handOff = new(InitialHandOffBytes);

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
    internal DefBinder(JsonSerializerOptions options, Dictionary<NamespacedId, Type> defTypes)
    {
        _options = options;
        _defTypes = new Dictionary<NamespacedId, Type>(defTypes);
        _writer = new Utf8JsonWriter(_handOff);
        _binding = new DefBinding(options, _writer);
    }

    /// <summary>Returns the writer the hand-off is written through.</summary>
    public void Dispose() => _writer.Dispose();

    /// <summary>Whether a def type is registered under this type ID, which a def file may name anything in.</summary>
    public bool Knows(NamespacedId typeId) => _defTypes.ContainsKey(typeId);

    /// <summary>
    /// The def bound to the record type registered for <paramref name="typeId"/>, or null when it has a
    /// fault. Every fault found is added to <paramref name="faults"/>, by the line it is at and then by the
    /// field path.
    /// </summary>
    /// <exception cref="ArgumentException">No def type is registered under that type ID.</exception>
    public BoundDef? Bind(
        NamespacedId typeId, NamespacedId id, WrittenFields def, ICollection<ContentError> faults)
    {
        if (!_defTypes.TryGetValue(typeId, out var defType))
        {
            throw new ArgumentException($"No def type '{typeId}' is registered.", nameof(typeId));
        }

        var typeInfo = _options.GetTypeInfo(defType);

        _handOff.ResetWrittenCount();
        _writer.Reset(_handOff);
        var binding = _binding;
        binding.StartOver(typeId, id);
        binding.Check(typeInfo, def, string.Empty);
        if (!binding.IsClean)
        {
            foreach (var fault in binding.Faults())
            {
                faults.Add(fault);
            }

            return null;
        }

        _writer.Flush();
        var reader = new Utf8JsonReader(_handOff.WrittenSpan);
        return new BoundDef(
            typeId, id, def.Where, JsonSerializer.Deserialize(ref reader, typeInfo)!, binding.Positions);
    }
}
