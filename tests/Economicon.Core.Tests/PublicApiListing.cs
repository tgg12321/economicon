// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Reflection;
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

    // The two values of those attributes that a constraint is written from; any other says nothing about null
    // (Roslyn, docs/features/nullable-metadata.md, "Type parameters").
    private const byte NotNull = 1;
    private const byte MayBeNull = 2;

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
        // Interfaces the base type already brings are the base type's API, not this type's.
        IEnumerable<string> inherited = type.GetInterfaces().Except(type.BaseType?.GetInterfaces() ?? [])
            .Select(implemented => TypeName(implemented))
            .Order(StringComparer.Ordinal);
        if (type.BaseType is { } parent && parent != typeof(object))
        {
            inherited = inherited.Prepend(TypeName(parent));
        }

        var parents = string.Join(", ", inherited);
        return $"{Access(type)} {Kind(type)} {type.FullName}{GenericParameters(type.GetGenericArguments())}"
            + (parents.Length == 0 ? "" : " : " + parents)
            + Attributes(type.CustomAttributes);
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
        var type = TypeName(field.FieldType, new NullabilityInfoContext().Create(field));
        return $"{access} {kind}{type} {field.Name}{value}{Attributes(field.CustomAttributes)}";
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

        var type = TypeName(property.PropertyType, new NullabilityInfoContext().Create(property));
        var index = property.GetIndexParameters() is { Length: > 0 } parameters
            ? "[" + string.Join(", ", parameters.Select(Parameter)) + "]"
            : "";
        return $"{type} {property.Name}{index} {{{accessors} }}{Attributes(property.CustomAttributes)}";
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

        var type = TypeName(raised.EventHandlerType!, new NullabilityInfoContext().Create(raised));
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
        return passing + TypeName(parameter.ParameterType, new NullabilityInfoContext().Create(parameter));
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
        parameters.Length == 0 ? "" : "<" + string.Join(", ", parameters.Select(GenericParameter)) + ">";

    private static string GenericParameter(Type parameter)
    {
        var types = parameter.GetGenericParameterConstraints().Select(constraint => TypeName(constraint));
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
    private static byte? Nullability(Type parameter)
    {
        var nullability = FirstArgument(parameter, NullableAttribute);
        for (var scope = (MemberInfo?)parameter.DeclaringMethod ?? parameter.DeclaringType; nullability is null && scope is not null; scope = scope.DeclaringType)
        {
            nullability = FirstArgument(scope, NullableContextAttribute);
        }

        return nullability;
    }

    private static byte? FirstArgument(MemberInfo member, string attributeName) =>
        member.CustomAttributes
            .FirstOrDefault(attribute => string.Equals(attribute.AttributeType.FullName, attributeName, StringComparison.Ordinal))
            ?.ConstructorArguments[0].Value as byte?;

    private static string TypeName(Type type, NullabilityInfo? nullability = null)
    {
        var annotation = nullability?.ReadState == NullabilityState.Nullable && !type.IsValueType ? "?" : "";
        if (type.IsByRef)
        {
            return TypeName(type.GetElementType()!, nullability);
        }

        if (type.IsArray)
        {
            var element = TypeName(type.GetElementType()!, nullability?.ElementType);
            return $"{element}[{new string(',', type.GetArrayRank() - 1)}]{annotation}";
        }

        if (type.IsPointer)
        {
            return TypeName(type.GetElementType()!) + "*";
        }

        if (!type.IsGenericType)
        {
            return (type.IsGenericParameter ? type.Name : type.FullName) + annotation;
        }

        var arguments = type.GetGenericArguments()
            .Select((argument, position) => TypeName(argument, nullability?.GenericTypeArguments.ElementAtOrDefault(position)));
        return $"{type.GetGenericTypeDefinition().FullName}<{string.Join(", ", arguments)}>{annotation}";
    }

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
}
