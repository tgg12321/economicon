// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The def types a load knows, each under its own type ID. The engine's own def types, a sample pack's and a
/// mod's all arrive through <see cref="Add{TDef}"/> and there is no other way in, so a def type a mod brings
/// is loaded, bound and checked exactly as an engine one is (design section 2, principle 3).
/// </summary>
/// <remarks>
/// An instance, held by whoever is loading: no static mutable state, so many worlds and many loads can run in
/// one process with different def types (design section 4.1).
/// </remarks>
public sealed class DefTypeRegistry
{
    // Registration order, so the resolver a load binds through is the same whatever a dictionary would do.
    private readonly List<IJsonTypeInfoResolver> _metadata = [];
    private readonly Dictionary<NamespacedId, Type> _defTypes = [];

    /// <summary>
    /// Registers <typeparamref name="TDef"/> as the record type of the def type <paramref name="typeId"/>.
    /// </summary>
    /// <param name="typeId">The def type's ID, which a def file names in its <c>type</c> field.</param>
    /// <param name="metadata">
    /// The source-generated metadata of the assembly that declares <typeparamref name="TDef"/>: a
    /// <c>JsonSerializerContext</c> carrying <c>[JsonSerializable(typeof(TDef))]</c>. Nothing is collected by
    /// reflection, so a def type the compiler has not been told about cannot be registered.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The type ID is already registered, or <typeparamref name="TDef"/> is not a def type the loader can
    /// bind: the message names the def type and what is wrong with it.
    /// </exception>
    public void Add<TDef>(NamespacedId typeId, IJsonTypeInfoResolver metadata)
        where TDef : class
    {
        ArgumentNullException.ThrowIfNull(metadata);
        if (_defTypes.TryGetValue(typeId, out var registered))
        {
            throw new ArgumentException(
                $"The def type '{typeId}' is already registered, as {registered.Name}.", nameof(typeId));
        }

        _defTypes.Add(typeId, typeof(TDef));
        if (!_metadata.Contains(metadata))
        {
            _metadata.Add(metadata);
        }
    }

    /// <summary>
    /// A binder over the def types registered so far. Registration happens before a load, so a def type added
    /// after this call belongs to the next load's binder and not to this one.
    /// </summary>
    internal DefBinder Binder() => new(OptionsOver(JsonTypeInfoResolver.Combine([.. _metadata])), _defTypes);

    /// <summary>
    /// How every def file is read: the camel-case names a def file writes, matched case-sensitively, and the
    /// engine's own converters for the two value types a def type is made of, so a def type declares neither.
    /// </summary>
    private static JsonSerializerOptions OptionsOver(IJsonTypeInfoResolver metadata)
    {
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = metadata,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new Fixed64JsonConverter(), new NamespacedIdJsonConverter() },
        };
        options.MakeReadOnly();
        return options;
    }
}
