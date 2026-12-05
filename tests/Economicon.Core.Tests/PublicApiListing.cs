// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.CompilerServices;

namespace Economicon.Core.Tests;

/// <summary>
/// Writes the public API of a set of types as text: one line per type and per member another assembly can
/// see, with everything a caller compiles against, in a fixed order.
/// </summary>
internal static class PublicApiListing
{
    private const BindingFlags Declared =
        BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    private const string NullableAttribute = "System.Runtime.CompilerServices.NullableAttribute";
    private const string NullableContextAttribute = "System.Runtime.CompilerServices.NullableContextAttribute";
    private const string TupleElementNamesAttribute = "System.Runtime.CompilerServices.TupleElementNamesAttribute";

    // The two values of those attributes that a constraint is written from; any other says nothing about null
    // (Roslyn, docs/features/nullable-metadata.md, "Type parameters").
    private const byte NotNull = 1;
    private const byte MayBeNull = 2;

    // Every attribute value in metadata starts with two bytes that say so (ECMA-335, II.23.3).
    private const int AttributeProlog = 2;

    // Attributes the listing already writes as `?`, `notnull`, `in`, `out` and a default value.
    private static readonly string[] ListedAnotherWay =
    [
        NullableAttribute,
        NullableContextAttribute,
        "System.Runtime.InteropServices.InAttribute",
        "System.Runtime.InteropServices.OutAttribute",
        "System.Runtime.InteropServices.OptionalAttribute",
    ];

    public static string Of(IEnumerable<Type> types)
    {
        var blocks = types.Where(IsVisibleToOtherAssemblies)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .Select(type => string.Join('\n', MembersOf(type).Select(member => "    " + member).Prepend(Header(type))));
        return string.Join("\n\n", blocks);
    }

    public static IEnumerable<string> MembersOf(Type type)
    {
        var properties = type.GetProperties(Declared);
        var events = type.GetEvents(Declared);
        var accessors = properties.SelectMany(property => property.GetAccessors(nonPublic: true))
            .Concat(events.SelectMany(raised => new[] { raised.AddMethod!, raised.RemoveMethod! }))
            .ToHashSet();
        IEnumerable<string?> members =
        [
            .. type.GetFields(Declared).Select(Field),
            .. type.GetConstructors(Declared).Select(Constructor),
            .. type.GetMethods(Declared).Where(method => !accessors.Contains(method)).Select(Method),
            .. properties.Select(Property),
            .. events.Select(Event),
        ];

        // Reflection promises no useful order, so the listing sorts by the text itself.
        return members.OfType<string>().Order(StringComparer.Ordinal);
    }

    private static bool IsVisibleToOtherAssemblies(Type type) =>
        Access(type) is not null && (type.DeclaringType is null || IsVisibleToOtherAssemblies(type.DeclaringType));

    private static string Header(Type type)
    {
        var written = Written(type);

        // Interfaces the base type already brings are the base type's API, not this type's, but for one the
        // type lists again: it has a row of its own there, with tuple element names and nullabilities of its own.
        var leftToTheBaseType = type.BaseType?.GetInterfaces().Where(brought => !written.ContainsKey(brought)) ?? [];
        IEnumerable<string> inherited = type.GetInterfaces().Except(leftToTheBaseType)
            .Select(implemented => TypeName(implemented, written))
            .Order(StringComparer.Ordinal);
        if (type.BaseType is { } parent && parent != typeof(object))
        {
            inherited = inherited.Prepend(TypeName(parent, written));
        }

        // The names of the tuples in the base type are on the type itself, and are written after the base type.
        var own = type.CustomAttributes
            .Where(attribute => !string.Equals(attribute.AttributeType.FullName, TupleElementNamesAttribute, StringComparison.Ordinal));
        var parents = string.Join(", ", inherited);
        return $"{Access(type)} {Kind(type)} {type.FullName}{GenericParameters(type.GetGenericArguments())}"
            + (parents.Length == 0 ? "" : " : " + parents)
            + Attributes(own);
    }

    private static string Kind(Type type) => type switch
    {
        { IsInterface: true } => "interface",
        { IsEnum: true } => "enum",
        { IsValueType: true } => "struct",
        { IsAbstract: true, IsSealed: true } => "static class",
        { IsAbstract: true } => "abstract class",
        { IsSealed: true } => "sealed class",
        _ => "class",
    };

    private static string? Field(FieldInfo field)
    {
        if (Access(field) is not { } access)
        {
            return null;
        }

        var kind = field.IsLiteral ? "const " : (field.IsStatic ? "static " : "") + (field.IsInitOnly ? "readonly " : "");
        var value = field.IsLiteral ? " = " + Literal(field.GetRawConstantValue()) : "";
        // The runtime has no modified type for a constant.
        var type = TypeName(field.IsLiteral ? field.FieldType : field.GetModifiedFieldType(), field.CustomAttributes, field);
        return $"{access} {kind}{ByReference(field.FieldType)}{type} {field.Name}{value}{Attributes(field.CustomAttributes)}";
    }

    private static string? Constructor(ConstructorInfo constructor) =>
        Access(constructor) is { } access
            ? $"{access} {constructor.DeclaringType!.Name}({Parameters(constructor)}){Attributes(constructor.CustomAttributes)}"
            : null;

    private static string? Method(MethodInfo method)
    {
        if (Access(method) is not { } access)
        {
            return null;
        }

        var returned = method.ReturnParameter;
        return $"{access} {Dispatch(method)}{PassedType(returned)}{Attributes(returned.CustomAttributes)} {method.Name}"
            + $"{GenericParameters(method.GetGenericArguments())}({Parameters(method)}){Attributes(method.CustomAttributes)}";
    }

    private static string? Property(PropertyInfo property)
    {
        var accessors = Accessor(property.GetMethod) + Accessor(property.SetMethod);
        if (accessors.Length == 0)
        {
            return null;
        }

        var type = TypeName(property.GetModifiedPropertyType(), property.CustomAttributes, property);

        // An indexer's parameters are read from an accessor: what the compiler wrote once for all of them is there.
        var parameters = (property.GetMethod ?? property.SetMethod)!.GetParameters()[..property.GetIndexParameters().Length];
        var index = parameters.Length == 0 ? "" : "[" + string.Join(", ", parameters.Select(Parameter)) + "]";
        return $"{ByReference(property.PropertyType)}{type} {property.Name}{index} {{{accessors} }}{Attributes(property.CustomAttributes)}";
    }

    private static string Accessor(MethodInfo? accessor)
    {
        if (accessor is null || Access(accessor) is not { } access)
        {
            return "";
        }

        var isInit = accessor.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));
        var verb = accessor.ReturnType != typeof(void) ? "get" : isInit ? "init" : "set";
        return $" {access} {Dispatch(accessor)}{verb};";
    }

    private static string? Event(EventInfo raised)
    {
        var add = raised.AddMethod!;
        if (Access(add) is not { } access)
        {
            return null;
        }

        var type = TypeName(add.GetParameters()[0].GetModifiedParameterType(), raised.CustomAttributes, raised);
        return $"{access} {Dispatch(add)}event {type} {raised.Name}{Attributes(raised.CustomAttributes)}";
    }

    private static string Parameters(MethodBase method) => string.Join(", ", method.GetParameters().Select(Parameter));

    private static string Parameter(ParameterInfo parameter) =>
        $"{PassedType(parameter)} {parameter.Name}"
        + (parameter.HasDefaultValue ? " = " + Literal(parameter.RawDefaultValue) : "")
        + Attributes(parameter.CustomAttributes);

    private static string PassedType(ParameterInfo parameter)
    {
        var passing = !parameter.ParameterType.IsByRef ? "" : parameter.IsOut ? "out " : parameter.IsIn ? "in " : "ref ";
        return passing + TypeName(parameter.GetModifiedParameterType(), parameter.CustomAttributes, parameter.Member);
    }

    private static string Dispatch(MethodInfo method)
    {
        var dispatch = method switch
        {
            { IsAbstract: true } => "abstract ",
            { IsVirtual: false } => "",
            _ when method.GetBaseDefinition() != method => method.IsFinal ? "sealed override " : "override ",

            // Implements an interface member; C# shows no modifier.
            { IsFinal: true } => "",
            _ => "virtual ",
        };
        return (method.IsStatic ? "static " : "") + dispatch;
    }

    private static string GenericParameters(Type[] parameters) =>
        parameters.Length == 0 ? "" : "<" + string.Join(", ", parameters.Select(AsDeclared).Select(GenericParameter)) + ">";

    // A nested type has a copy of each type parameter of the types around it. The compiler leaves a copy's
    // nullability out where it equals the context of the type that declares the parameter, whatever the
    // nested type's own context is, so only the declaring type's parameter can be read.
    private static Type AsDeclared(Type parameter)
    {
        while (parameter.DeclaringMethod is null
            && parameter.DeclaringType!.DeclaringType?.GetGenericArguments() is { } enclosing
            && parameter.GenericParameterPosition < enclosing.Length)
        {
            parameter = enclosing[parameter.GenericParameterPosition];
        }

        return parameter;
    }

    private static string GenericParameter(Type parameter)
    {
        var written = Written(parameter);
        var context = Context(DeclaredBy(parameter));

        // `struct` is in metadata as a System.ValueType constraint. No source names it, so the compiler never
        // annotates it and the context says nothing about it.
        var types = parameter.GetGenericParameterConstraints()
            .Select(constraint => TypeName(constraint, written, constraint == typeof(ValueType) ? null : context));
        var constraints = string.Join(", ", types.Prepend(NullabilityConstraint(parameter)).OfType<string>());
        return parameter.Name
            + (parameter.GenericParameterAttributes == GenericParameterAttributes.None ? "" : $" ({parameter.GenericParameterAttributes})")
            + (constraints.Length == 0 ? "" : " : " + constraints)
            + Attributes(parameter.CustomAttributes);
    }

    // The constraints the runtime's flags do not hold. `unmanaged` needs nothing here: it is an attribute.
    private static string? NullabilityConstraint(Type parameter)
    {
        var isReferenceType = parameter.GenericParameterAttributes.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint);
        return (isReferenceType, Nullability(parameter)) switch
        {
            (true, MayBeNull) => "class?",
            (false, NotNull) => "notnull",
            _ => null,
        };
    }

    // The compiler writes a type parameter's nullability on the parameter, or leaves it out where it equals
    // the one value it wrote on the nearest method or type around it. Which of the two depends on the other
    // members there, so the listing reads the value, never the attribute.
    private static byte? Nullability(Type parameter) =>
        FirstArgument(parameter.CustomAttributes, NullableAttribute) as byte? ?? Context(DeclaredBy(parameter));

    private static MemberInfo DeclaredBy(Type parameter) => (MemberInfo?)parameter.DeclaringMethod ?? parameter.DeclaringType!;

    // The one nullability the compiler wrote for every type a method or a type names with none of its own:
    // on that declaration, or on the nearest type around it.
    private static byte? Context(MemberInfo declaration)
    {
        byte? context = null;
        for (var scope = declaration; context is null && scope is not null; scope = scope.DeclaringType)
        {
            context = FirstArgument(scope.CustomAttributes, NullableContextAttribute) as byte?;
        }

        return context;
    }

    private static object? FirstArgument(IEnumerable<CustomAttributeData> attributes, string attributeName) =>
        attributes
            .FirstOrDefault(attribute => string.Equals(attribute.AttributeType.FullName, attributeName, StringComparison.Ordinal))
            ?.ConstructorArguments[0].Value;

    // What the compiler wrote for the types a declaration names: the base type and the interfaces of a type,
    // or the constraints of a type parameter. Reflection shows the attributes of the first only; the metadata
    // tables hold all three. A type built at run time has no tables to read.
    private static Dictionary<Type, Annotations> Written(Type declaration)
    {
        var written = new Dictionary<Type, Annotations>();
        if (Metadata(declaration.Assembly) is { } metadata)
        {
            foreach (var (named, attributes) in NamedBy(declaration, metadata))
            {
                var row = new Row(attributes, metadata, declaration.Module);
                written[named] = new(Nullabilities(row), TupleElementNames(row));
            }
        }

        return written;
    }

    private static unsafe MetadataReader? Metadata(Assembly assembly) =>
        assembly.TryGetRawMetadata(out var tables, out var length) ? new MetadataReader(tables, length) : null;

    private static IEnumerable<(Type Named, CustomAttributeHandleCollection Attributes)> NamedBy(Type declaration, MetadataReader metadata)
    {
        var handle = MetadataTokens.EntityHandle(declaration.MetadataToken);
        if (declaration.IsGenericParameter)
        {
            var ofType = declaration.DeclaringType?.GetGenericArguments();
            var ofMethod = declaration.DeclaringMethod?.GetGenericArguments();
            return metadata.GetGenericParameter((GenericParameterHandle)handle).GetConstraints()
                .Select(metadata.GetGenericParameterConstraint)
                .Select(constraint => (Resolved(constraint.Type, ofType, ofMethod), constraint.GetCustomAttributes()));
        }

        var definition = metadata.GetTypeDefinition((TypeDefinitionHandle)handle);
        var interfaces = definition.GetInterfaceImplementations()
            .Select(metadata.GetInterfaceImplementation)
            .Select(implementation => (Resolved(implementation.Interface, declaration.GetGenericArguments(), null), implementation.GetCustomAttributes()));
        return declaration.BaseType is { } parent ? interfaces.Append((parent, definition.GetCustomAttributes())) : interfaces;

        Type Resolved(EntityHandle named, Type[]? typeArguments, Type[]? methodArguments) =>
            declaration.Module.ResolveType(MetadataTokens.GetToken(named), typeArguments, methodArguments);
    }

    // The argument of the compiler's NullableAttribute among a row's attributes: one byte for each type in a
    // type's name, or a single byte that stands for all of them (Roslyn, docs/features/nullable-metadata.md).
    private static IEnumerable<byte>? Nullabilities(Row row)
    {
        if (Argument(row, NullableAttribute) is not { } found)
        {
            return null;
        }

        var (constructor, argument) = found;
        return constructor.GetParameters()[0].ParameterType.IsArray
            ? argument.ReadBytes(argument.ReadInt32())
            : Throughout(argument.ReadByte());
    }

    // The compiler's TupleElementNamesAttribute among a row's attributes, written as reflection writes the
    // attribute where it shows it, on a member or a type: the names of the tuples in a type's name.
    private static string? TupleElementNames(Row row)
    {
        if (Argument(row, TupleElementNamesAttribute) is not { } found)
        {
            return null;
        }

        var argument = found.Argument;
        var names = new string?[argument.ReadInt32()];
        for (var element = 0; element < names.Length; element++)
        {
            names[element] = argument.ReadSerializedString();
        }

        return $" [{TupleElementNamesAttribute}(new String[{names.Length}] {{ {string.Join(", ", names.Select(Literal))} }})]";
    }

    // The argument of the attribute of that name among a row's attributes, and the constructor it is passed to.
    private static (MethodBase Constructor, BlobReader Argument)? Argument(Row row, string attributeName)
    {
        foreach (var attribute in row.Attributes.Select(row.Metadata.GetCustomAttribute))
        {
            var constructor = row.Module.ResolveMethod(MetadataTokens.GetToken(attribute.Constructor))!;
            if (string.Equals(constructor.DeclaringType!.FullName, attributeName, StringComparison.Ordinal))
            {
                var argument = row.Metadata.GetBlobReader(attribute.Value);
                argument.Offset += AttributeProlog;
                return (constructor, argument);
            }
        }

        return null;
    }

    // A type named by a declaration, with what is written for it there. Where the compiler wrote no
    // nullabilities, each of them equals the one value of the context.
    private static string TypeName(Type type, Dictionary<Type, Annotations> written, byte? context = null)
    {
        var annotations = written.GetValueOrDefault(type);
        using var nullabilities = (annotations.Nullabilities ?? Throughout(context.GetValueOrDefault())).GetEnumerator();
        return TypeName(type, nullabilities) + annotations.TupleElementNames;
    }

    // The type of a member, a parameter or a return value, as it is declared: with the nullabilities the
    // compiler wrote on it or, where it wrote none, the one value of the context around it. The runtime's
    // NullabilityInfoContext is not used. It loses its place among the bytes after a pointer or a type
    // parameter that is a value type, and it says whether a value can be null, which an attribute or a type
    // argument changes, where the listing needs what the source says. The type is the member's modified type:
    // no other holds all of a function pointer.
    private static string TypeName(Type type, IEnumerable<CustomAttributeData> attributes, MemberInfo declaration)
    {
        var declared = FirstArgument(attributes, NullableAttribute) switch
        {
            byte throughout => Throughout(throughout),
            IEnumerable<CustomAttributeTypedArgument> each => each.Select(one => (byte)one.Value!),
            _ => Throughout(Context(declaration).GetValueOrDefault()),
        };
        using var nullabilities = declared.GetEnumerator();
        return TypeName(type, nullabilities);
    }

    // One nullability for every type in a name, however many there are.
    private static IEnumerable<byte> Throughout(byte nullability) => Enumerable.Repeat(nullability, int.MaxValue);

    // The compiler writes one byte for each type in the name, outermost first, but none for a value type with
    // no type arguments or for Nullable<T> itself (Roslyn, docs/features/nullable-metadata.md). A type
    // parameter always has one, also where its constraint makes it a value type. Passing by reference adds none.
    private static string TypeName(Type type, IEnumerator<byte> nullabilities)
    {
        if (type.IsByRef)
        {
            return TypeName(type.GetElementType()!, nullabilities);
        }

        var isPlainValueType = type.IsValueType && !type.IsGenericType && !type.IsGenericParameter;
        var hasNoByte = isPlainValueType || Nullable.GetUnderlyingType(type) is not null;
        var annotation = !hasNoByte && nullabilities.MoveNext() && nullabilities.Current == MayBeNull ? "?" : "";
        // Neither kind of pointer can be nullable, but each has a byte, which is read above.
        if (type.IsFunctionPointer)
        {
            return FunctionPointer(type, nullabilities);
        }

        if (type.IsArray)
        {
            return $"{Part(type.GetElementType()!)}[{new string(',', type.GetArrayRank() - 1)}]{annotation}";
        }

        if (type.IsPointer)
        {
            return Part(type.GetElementType()!) + "*";
        }

        if (!type.IsGenericType)
        {
            return (type.IsGenericParameter ? type.Name : type.FullName) + annotation;
        }

        return $"{type.GetGenericTypeDefinition().FullName}<{string.Join(", ", type.GetGenericArguments().Select(Part))}>{annotation}";

        // The element of an array or a pointer, or a type argument: its bytes follow.
        string Part(Type part) => TypeName(part, nullabilities);
    }

    // A function pointer as C# writes it: how it is called, its parameters, its return type last. Its bytes
    // are in another order: after its own, the return type's come before the parameters' (Roslyn,
    // FunctionPointerMethodSymbol.AddNullableTransforms). It has no parameters to hold `in` and `out`, so
    // they are modifiers of the type, which only a member's modified type has; a type from anywhere else
    // says no more of how it is called than managed or unmanaged.
    private static string FunctionPointer(Type pointer, IEnumerator<byte> nullabilities)
    {
        var conventions = pointer.GetFunctionPointerCallingConventions();
        var returnType = pointer.GetFunctionPointerReturnType();

        // Some calling conventions are optional modifiers of the return type, and are written once.
        var returned = Passed(returnType, returnType.GetOptionalCustomModifiers().Except(conventions));
        var parameters = pointer.GetFunctionPointerParameterTypes().Select(parameter => Passed(parameter, parameter.GetOptionalCustomModifiers()));
        var called = !pointer.IsUnmanagedFunctionPointer ? ""
            : conventions.Length == 0 ? " unmanaged"
            : $" unmanaged[{string.Join(", ", conventions.Select(convention => convention.FullName))}]";
        return $"delegate*{called}<{string.Join(", ", [.. parameters, returned])}>";

        string Passed(Type passed, IEnumerable<Type> optionalModifiers) =>
            ByReference(passed)
            + TypeName(passed, nullabilities)
            + Modifiers("modreq", passed.GetRequiredCustomModifiers())
            + Modifiers("modopt", optionalModifiers);
    }

    // A type's name leaves out that it is by reference: what stands before it says how, and a parameter and
    // a return value have `in` and `out` beside `ref`.
    private static string ByReference(Type type) => type.IsByRef ? "ref " : "";

    private static string Modifiers(string kind, IEnumerable<Type> modifiers) =>
        string.Concat(modifiers.Select(modifier => $" {kind}({modifier.FullName})"));

    private static string Literal(object? value) => value switch
    {
        null => "null",
        string text => $"\"{text}\"",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    private static string Attributes(IEnumerable<CustomAttributeData> attributes) =>
        string.Concat(attributes.Where(IsPartOfTheApi).Select(attribute => " " + attribute).Order(StringComparer.Ordinal));

    // A state machine attribute names a compiler-generated type whose name changes when an unrelated member
    // is added.
    private static bool IsPartOfTheApi(CustomAttributeData attribute) =>
        !ListedAnotherWay.Contains(attribute.AttributeType.FullName, StringComparer.Ordinal)
        && !attribute.AttributeType.IsAssignableTo(typeof(StateMachineAttribute));

    private static string? Access(Type type) =>
        Access(type.IsPublic || type.IsNestedPublic, type.IsNestedFamily, type.IsNestedFamORAssem);

    private static string? Access(FieldInfo field) => Access(field.IsPublic, field.IsFamily, field.IsFamilyOrAssembly);

    private static string? Access(MethodBase method) => Access(method.IsPublic, method.IsFamily, method.IsFamilyOrAssembly);

    private static string? Access(bool isPublic, bool isProtected, bool isProtectedInternal) =>
        isPublic ? "public" : isProtected ? "protected" : isProtectedInternal ? "protected internal" : null;

    // The attributes of one row of the metadata tables, and what it takes to read them.
    private readonly record struct Row(CustomAttributeHandleCollection Attributes, MetadataReader Metadata, Module Module);

    // What the compiler wrote on a row for the type the row names.
    private readonly record struct Annotations(IEnumerable<byte>? Nullabilities, string? TupleElementNames);
}
