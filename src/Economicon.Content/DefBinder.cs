// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Economicon.Content;

/// <summary>
/// Binds one def's position tree to an immutable instance of its def type, through System.Text.Json's source
/// generation and with no reflection.
/// </summary>
/// <remarks>
/// Two halves, for the reason in work/m3-defs-binding/progress.md (T3). The generated metadata says what
/// fields the def type has, which are required and what each one holds, so the tree is checked against it
/// field by field: every fault is reported with the pack, file and line of the value it is about, and one
/// faulty field never hides the next. Only a def with no faults is then handed to the generated deserializer,
/// which is the one thing that can build an immutable record - the generated setter of an init-only property
/// throws by design - so a half-built def never exists and no fault can follow from another.
/// </remarks>
internal sealed class DefBinder
{
    // One def of the content-read shape is about 300 bytes on the hand-off; the buffer grows to the largest
    // def a pack holds and is then reused for every def after it.
    private const int InitialHandOffBytes = 1024;

    /// <summary>The field that names a def's type; the loader reads it to know which def type to bind.</summary>
    public const string TypeField = "type";

    /// <summary>The field that names a def's own ID; the loader reads it, and no def type declares it.</summary>
    public const string IdField = "id";

    private readonly JsonSerializerOptions _options;
    private readonly ArrayBufferWriter<byte> _handOff = new(InitialHandOffBytes);

    /// <summary>
    /// A binder over the source-generated metadata of the registered def types: a
    /// <c>JsonSerializerContext</c> per pack of types, or several of them combined. Nothing else is a def
    /// type, so nothing else can be bound.
    /// </summary>
    public DefBinder(IJsonTypeInfoResolver defTypes)
    {
        _options = new JsonSerializerOptions
        {
            // The resolver carries the generated metadata, so no contract is ever collected by reflection.
            TypeInfoResolver = defTypes,

            // A content file is written in camel case, and matched case-sensitively, which is the default.
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

            // The engine's own, so a def type declares nothing but its record and one [JsonSerializable].
            Converters = { new Fixed64JsonConverter(), new NamespacedIdJsonConverter() },
        };
        _options.MakeReadOnly();
    }

    /// <summary>
    /// The def bound to <paramref name="defType"/>, or null when it has a fault. Every fault found is added
    /// to <paramref name="faults"/>, in the order the fields were written, with missing fields last.
    /// </summary>
    public BoundDef? Bind(Type defType, DefValue def, ICollection<DefFault> faults)
    {
        var typeInfo = _options.GetTypeInfo(defType);

        _handOff.ResetWrittenCount();
        using var writer = new Utf8JsonWriter(_handOff);
        var binding = new Binding(_options, writer, faults);
        binding.Check(typeInfo, def, string.Empty);
        if (!binding.IsClean)
        {
            return null;
        }

        writer.Flush();
        var reader = new Utf8JsonReader(_handOff.WrittenSpan);
        return new BoundDef(JsonSerializer.Deserialize(ref reader, typeInfo)!, binding.Positions);
    }

    /// <summary>
    /// One def's walk: the faults found, the positions collected, and the hand-off written as long as no
    /// fault has been found. After the first fault nothing more is written - the hand-off is thrown away -
    /// while the walk goes on, so the def's remaining fields are still checked.
    /// </summary>
    private sealed class Binding(JsonSerializerOptions options, Utf8JsonWriter writer, ICollection<DefFault> faults)
    {
        private readonly List<BoundField> _positions = [];

        public bool IsClean { get; private set; } = true;

        public BoundField[] Positions => [.. _positions];

        public void Check(JsonTypeInfo defType, DefValue value, string path)
        {
            if (value.Kind != DefValueKind.Record)
            {
                Fault(DefFaultKind.WrongValueType, value, path, $"a record was wanted, {Written(value.Kind)} is here");
                return;
            }

            if (IsClean)
            {
                writer.WriteStartObject();
            }

            foreach (var (name, field) in value.Fields)
            {
                // Only on the def itself: inside a nested record these are fields like any other, so a
                // stray one is reported rather than quietly passed over.
                if (path.Length == 0 && IsTheLoaders(name))
                {
                    continue;
                }

                var property = PropertyNamed(defType, name);
                if (property is null)
                {
                    Fault(DefFaultKind.UnknownField, field, Join(path, name),
                        $"'{name}' is not a field of {defType.Type.Name}");
                    continue;
                }

                _positions.Add(new BoundField(Join(path, name), field.Position));
                if (IsClean)
                {
                    writer.WritePropertyName(property.Name);
                }

                WriteField(property.PropertyType, Join(path, name), field);
            }

            ReportMissing(defType, value, path);
            if (IsClean)
            {
                writer.WriteEndObject();
            }
        }

        // A field that is there but wrong is never also reported missing: presence is the name being written,
        // whatever its value turned out to be.
        private void ReportMissing(JsonTypeInfo defType, DefValue value, string path)
        {
            foreach (var property in defType.Properties)
            {
                if (property.IsRequired && !IsWritten(value, property.Name))
                {
                    Fault(DefFaultKind.MissingRequiredField, value, Join(path, property.Name),
                        $"{defType.Type.Name} needs a field '{property.Name}' and this one has none");
                }
            }
        }

        private void WriteField(Type fieldType, string path, DefValue value)
        {
            if (fieldType == typeof(long))
            {
                WriteWhole(path, value);
                return;
            }

            if (fieldType == typeof(Core.Fixed64))
            {
                WriteStep(path, value);
                return;
            }

            if (fieldType == typeof(bool))
            {
                WriteTruth(path, value);
                return;
            }

            if (fieldType == typeof(string))
            {
                WriteText(path, value);
                return;
            }

            if (fieldType == typeof(Core.NamespacedId))
            {
                WriteReference(path, value);
                return;
            }

            var fieldInfo = options.GetTypeInfo(fieldType);
            if (fieldInfo.Kind == JsonTypeInfoKind.Enumerable)
            {
                WriteList(fieldInfo, path, value);
                return;
            }

            Check(fieldInfo, value, path);
        }

        private void WriteList(JsonTypeInfo listType, string path, DefValue value)
        {
            if (value.Kind != DefValueKind.List)
            {
                Fault(DefFaultKind.WrongValueType, value, path, $"a list was wanted, {Written(value.Kind)} is here");
                return;
            }

            if (IsClean)
            {
                writer.WriteStartArray();
            }

            for (var index = 0; index < value.Items.Count; index++)
            {
                var item = value.Items[index];
                var itemPath = FormattableString.Invariant($"{path}[{index}]");
                _positions.Add(new BoundField(itemPath, item.Position));
                WriteField(listType.ElementType!, itemPath, item);
            }

            if (IsClean)
            {
                writer.WriteEndArray();
            }
        }

        private void WriteWhole(string path, DefValue value)
        {
            if (!IsNumber(path, value))
            {
                return;
            }

            if (!Core.NumberText.TryParseWhole(value.Text, out var whole, out var reason))
            {
                Fault(DefFaultKind.BadNumber, value, path, $"'{value.Text}' is not a count: {reason}");
                return;
            }

            if (IsClean)
            {
                writer.WriteNumberValue(whole);
            }
        }

        private void WriteStep(string path, DefValue value)
        {
            if (!IsNumber(path, value))
            {
                return;
            }

            if (!Core.NumberText.TryParseFixed64(value.Text, out var step, out var reason))
            {
                Fault(DefFaultKind.BadNumber, value, path, $"'{value.Text}' is not a number here: {reason}");
                return;
            }

            // The raw step, so the converter on the other side reads one integer and no text twice.
            if (IsClean)
            {
                writer.WriteNumberValue(step.Raw);
            }
        }

        private void WriteTruth(string path, DefValue value)
        {
            if (value.Kind is not (DefValueKind.True or DefValueKind.False))
            {
                Fault(DefFaultKind.WrongValueType, value, path,
                    $"true or false was wanted, {Written(value.Kind)} is here");
                return;
            }

            if (IsClean)
            {
                writer.WriteBooleanValue(value.Kind == DefValueKind.True);
            }
        }

        private void WriteText(string path, DefValue value)
        {
            if (value.Kind != DefValueKind.Text)
            {
                Fault(DefFaultKind.WrongValueType, value, path, $"text was wanted, {Written(value.Kind)} is here");
                return;
            }

            if (IsClean)
            {
                writer.WriteStringValue(value.Text);
            }
        }

        private void WriteReference(string path, DefValue value)
        {
            if (value.Kind != DefValueKind.Text)
            {
                Fault(DefFaultKind.WrongValueType, value, path,
                    $"a reference of the form 'pack:name' was wanted, {Written(value.Kind)} is here");
                return;
            }

            var reason = Core.NamespacedId.ReasonItIsNotAnId(value.Text);
            if (reason is not null)
            {
                Fault(DefFaultKind.WrongValueType, value, path,
                    $"'{value.Text}' is not a reference of the form 'pack:name': {reason}");
                return;
            }

            if (IsClean)
            {
                writer.WriteStringValue(value.Text);
            }
        }

        private bool IsNumber(string path, DefValue value)
        {
            if (value.Kind == DefValueKind.Number)
            {
                return true;
            }

            Fault(DefFaultKind.WrongValueType, value, path, $"a number was wanted, {Written(value.Kind)} is here");
            return false;
        }

        private void Fault(DefFaultKind kind, DefValue at, string path, string message)
        {
            IsClean = false;
            faults.Add(new DefFault(kind, at.Position, path, message));
        }

        // The loader has read these two off the def before it knows which def type this is, so they are not
        // the def type's to have and not unknown fields either (progress.md, T3: the def file layout).
        private static bool IsTheLoaders(string name)
            => string.Equals(name, TypeField, StringComparison.Ordinal)
            || string.Equals(name, IdField, StringComparison.Ordinal);

        private static JsonPropertyInfo? PropertyNamed(JsonTypeInfo defType, string name)
        {
            foreach (var property in defType.Properties)
            {
                if (string.Equals(property.Name, name, StringComparison.Ordinal))
                {
                    return property;
                }
            }

            return null;
        }

        private static bool IsWritten(DefValue value, string name)
        {
            foreach (var (written, _) in value.Fields)
            {
                if (string.Equals(written, name, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

        private static string Written(DefValueKind kind) => kind switch
        {
            DefValueKind.Record => "a record",
            DefValueKind.List => "a list",
            DefValueKind.Text => "text",
            DefValueKind.Number => "a number",
            DefValueKind.True => "true",
            DefValueKind.False => "false",
            _ => "nothing at all",
        };
    }
}
