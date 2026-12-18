// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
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
    // Registration order, so the resolver a load binds through, and the order a binder learns the def types
    // in, are the same whatever a dictionary would do.
    private readonly List<IJsonTypeInfoResolver> _metadata = [];
    private readonly List<(NamespacedId TypeId, Type Record)> _inOrder = [];
    private readonly Dictionary<NamespacedId, Type> _defTypes = [];
    private bool _closed;

    /// <summary>
    /// A registry is made where the modules declare their def types, which is the module pass in
    /// <c>Economicon.Sim</c> and nowhere else: a def type reaches a load only through a module, so nothing
    /// outside can make a registry of its own to register into.
    /// </summary>
    internal DefTypeRegistry()
    {
    }

    /// <summary>How many def types are registered: zero when no module brought one.</summary>
    public int Count => _inOrder.Count;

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
    /// The type ID is already registered, or <typeparamref name="TDef"/> is not a record a def file can be
    /// bound to: the message names the def type and what is wrong with it.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The modules have finished registering. A def type is declared while the modules register and not
    /// afterwards, so every load of this registry knows the same def types.
    /// </exception>
    public void Add<TDef>(NamespacedId typeId, IJsonTypeInfoResolver metadata)
        where TDef : class
    {
        ArgumentNullException.ThrowIfNull(metadata);
        if (_closed)
        {
            throw new InvalidOperationException(
                $"The def type '{typeId}' cannot be registered: the modules have finished registering their " +
                $"def types. A module declares its def types in its own registration call.");
        }

        if (_defTypes.TryGetValue(typeId, out var registered))
        {
            throw new ArgumentException(
                $"The def type '{typeId}' is already registered, as {registered.Name}.", nameof(typeId));
        }

        var reason = ReasonItCannotBind(typeof(TDef), ReadWith(metadata));
        if (reason is not null)
        {
            throw new ArgumentException($"The def type '{typeId}' cannot be loaded: {reason}", nameof(typeId));
        }

        _defTypes.Add(typeId, typeof(TDef));
        _inOrder.Add((typeId, typeof(TDef)));
        if (!_metadata.Contains(metadata))
        {
            _metadata.Add(metadata);
        }
    }

    /// <summary>
    /// Takes no further def type: the module pass calls this when every module has registered, so a load, a
    /// binder and an ID table all see the same def types whenever they are made.
    /// </summary>
    internal void Close() => _closed = true;

    /// <summary>A binder over the def types the modules registered.</summary>
    internal DefBinder Binder() => new(JsonTypeInfoResolver.Combine([.. _metadata]), _inOrder);

    /// <summary>
    /// How every def file of this load is read, for the stage after binding that reads the rules a def
    /// carries: the same options the binder bound through, so a field's kind is the one it was bound as.
    /// </summary>
    internal JsonSerializerOptions Reading() => ReadWith(JsonTypeInfoResolver.Combine([.. _metadata]));

    /// <summary>Every def type of this load, in registration order.</summary>
    internal IReadOnlyList<(NamespacedId TypeId, Type Record)> DefTypes => _inOrder;

    /// <summary>
    /// The ID of every def type registered here, in registration order, which is the order a load binds and
    /// reports them in. Public so that whoever is to say something about every kind of content there is -
    /// the command line that writes the editor schemas, a game's or a mod's own tooling - can ask the
    /// registry rather than keeping a second list beside it.
    /// </summary>
    public ImmutableArray<NamespacedId> TypeIds => [.. _inOrder.Select(each => each.TypeId)];

    /// <summary>
    /// The record a def of this type binds to. Whatever reads or writes a def's fields asks here, so the
    /// fields a def type has are the fields it was registered with and nothing else.
    /// </summary>
    internal Type RecordOf(NamespacedId typeId)
    {
        foreach (var (registered, record) in _inOrder)
        {
            if (registered.Equals(typeId))
            {
                return record;
            }
        }

        throw new ArgumentException(
            $"No def type '{typeId}' is registered here, so nothing says what fields a def of it has.",
            nameof(typeId));
    }

    /// <summary>
    /// Why no def file could be bound to this record, or null when one can: a field of a C# type the binder
    /// cannot hold, a field under a reserved name, or a field that is neither required nor nullable - which a
    /// file could leave out and which would then bind to nothing at all, because a property initializer does
    /// not survive the generated deserializer (progress.md, T3). Refusing these when the def type is
    /// registered puts the mistake in front of whoever wrote the record rather than in somebody's pack.
    /// </summary>
    private static string? ReasonItCannotBind(Type defType, JsonSerializerOptions options)
    {
        if (!options.TryGetTypeInfo(defType, out _))
        {
            return $"{defType.Name} has no source-generated metadata here. Declare " +
                $"[JsonSerializable(typeof({defType.Name}))] on a JsonSerializerContext in the assembly that " +
                $"declares it, and register it with that context.";
        }

        return DefFieldType.Of(defType, options).Kind == DefFieldKind.Record
            ? ReasonAFieldCannotBind(defType, defType, options, [defType], string.Empty)
            : $"{defType.Name} is not a record of fields.";
    }

    private static string? ReasonAFieldCannotBind(Type defType, Type record, JsonSerializerOptions options,
        List<Type> inside, string path)
    {
        foreach (var property in options.GetTypeInfo(record).Properties)
        {
            var field = path.Length == 0 ? property.Name : $"{path}.{property.Name}";
            if (ReservedFieldNames.Includes(property.Name))
            {
                return $"{defType.Name} has a field '{field}', and '{property.Name}' is a name the loader and " +
                    $"patching keep: {string.Join(", ", ReservedFieldNames.All)}.";
            }

            if (!property.IsRequired && !property.IsSetNullable)
            {
                return $"{defType.Name} has a field '{field}' that is neither required nor of a nullable " +
                    $"type. A def file could leave it out, and it would then bind to nothing at all: declare " +
                    $"it 'required', or make its type nullable so that absent reads as null.";
            }

            var reason = ReasonAFieldTypeCannotBind(defType, property.PropertyType, options, inside, field);
            if (reason is not null)
            {
                return reason;
            }
        }

        return null;
    }

    private static string? ReasonAFieldTypeCannotBind(Type defType, Type fieldType, JsonSerializerOptions options,
        List<Type> inside, string field)
    {
        var kind = DefFieldType.Of(fieldType, options);
        switch (kind.Kind)
        {
            case DefFieldKind.List:
                return ReasonAFieldTypeCannotBind(defType, kind.Element!, options, inside, $"{field}[]");

            case DefFieldKind.Record when inside.Contains(fieldType):
                return $"{defType.Name} has a field '{field}' of type {fieldType.Name}, which is already part " +
                    $"of this def type: a def is a finite tree, so it cannot contain itself.";

            case DefFieldKind.Record:
                inside.Add(fieldType);
                var reason = ReasonAFieldCannotBind(defType, fieldType, options, inside, field);
                inside.Remove(fieldType);
                return reason;

            // A rule belongs to the def that carries it, which is what its own fields and its errors name,
            // so it is a field of the def or an item of one of the def's own lists. A nested record holding
            // one is refused rather than quietly left uncompiled.
            case DefFieldKind.Rule or DefFieldKind.Modifier or DefFieldKind.Effect when inside.Count > 1:
                return $"{defType.Name} has a field '{field}' holding a rule inside a nested record. A rule " +
                    $"is a field of the def itself, or an item of a list the def holds.";

            // A rule field says what its rule must give, and a TargetFormula takes that from the value a
            // modifier or an effect changes, so outside one there is nothing for it to take it from.
            case DefFieldKind.Rule when fieldType == typeof(TargetFormula):
                return $"{defType.Name} has a field '{field}' of type {nameof(TargetFormula)}, which is the " +
                    $"value of a modifier or an effect and takes its type from the value it changes. A def " +
                    $"field holding a rule says what the rule gives: declare it a {nameof(StepFormula)}, a " +
                    $"{nameof(WholeFormula)} or a {nameof(RuleCondition)}.";

            case DefFieldKind.Unsupported:
                return $"{defType.Name} has a field '{field}' of type {fieldType}, which a def file cannot " +
                    $"hold. A field holds a whole number, a Fixed64, true or false, text, a reference of the " +
                    $"form 'pack:name', a rule, a modifier, an effect, a list of those, or a nested record " +
                    $"of those. A collection field must be an ordered list such as an array or List<T>: " +
                    $"a set's order is not the same on every run.";

            default:
                return null;
        }
    }

    /// <summary>
    /// How a def file is read where no def is built from it: what checks a def type, what checks a def's
    /// written fields, and what prints one. A reference read through these resolves to no def at all, which
    /// is right where nothing reads one.
    /// </summary>
    internal static JsonSerializerOptions ReadWith(IJsonTypeInfoResolver metadata) =>
        ReadWith(metadata, DefSlots.Of([]));

    /// <summary>
    /// How every def file is read: the camel-case names a def file writes, matched case-sensitively, and the
    /// engine's own converters for the value types a def type is made of, so a def type declares none of
    /// them. A reference field reads as the dense ID <paramref name="slots"/> gives the def it names, which
    /// is why one set of options belongs to one load.
    /// </summary>
    internal static JsonSerializerOptions ReadWith(IJsonTypeInfoResolver metadata, DefSlots slots)
    {
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = metadata,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters =
            {
                new Fixed64JsonConverter(),
                new ContentRefJsonConverter(slots),
                new StepFormulaJsonConverter(),
                new WholeFormulaJsonConverter(),
                new RuleConditionJsonConverter(),
                new TargetFormulaJsonConverter(),
            },
        };
        options.MakeReadOnly();
        return options;
    }
}
