// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Economicon.Analyzers;

/// <summary>
/// One marked struct, read down to the file the generator adds to it. What leaves here is two strings, so
/// nothing a compilation owns is held between runs of the generator, and an edit that changes neither string
/// leaves the compiler's copy of the file in place.
/// </summary>
internal static class ByteFormatSource
{
    private const string Writer = "global::Economicon.Core.ByteWriter";
    private const string Reader = "global::Economicon.Core.ByteReader";

    // Generated calls that are not inlined cost 1.5 times hand-written ones under the JIT and over twice in
    // the native build; inlined they cost the same (work/m2-binary-format/progress.md, T5's table).
    private const string Inlined =
        "[global::System.Runtime.CompilerServices.MethodImpl("
        + "global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]";

    // The kinds with a fixed size, by the name C# gives each type, against the name the writer's and the
    // reader's methods give it (WriteInt32, ReadInt32).
    private static readonly Dictionary<string, string> KindOfType = new(StringComparer.Ordinal)
    {
        ["byte"] = "Byte",
        ["sbyte"] = "SByte",
        ["short"] = "Int16",
        ["ushort"] = "UInt16",
        ["int"] = "Int32",
        ["uint"] = "UInt32",
        ["long"] = "Int64",
        ["ulong"] = "UInt64",
        ["bool"] = "Bool",
        ["global::Economicon.Core.Fixed64"] = "Fixed64",
        ["global::Economicon.Core.EntityId"] = "EntityId",
    };

    /// <summary>
    /// What the generator makes of one marked struct: the file to add, under its name, or the refusals to
    /// report.
    /// </summary>
    public static ((string File, string Text)? Writes, ImmutableArray<ByteFormatRefusal> Refuses) Of(
        GeneratorAttributeSyntaxContext found)
    {
        // The attribute goes on structs only, so anything else is already the compiler's own error (CS0592).
        if (found.TargetSymbol is not INamedTypeSymbol { TypeKind: TypeKind.Struct } type
            || found.TargetNode is not TypeDeclarationSyntax node)
        {
            return (null, []);
        }

        var marker = found.Attributes[0].AttributeClass;
        var members = type.GetMembers().OfType<IFieldSymbol>().Where(field => !field.IsStatic).ToArray();
        var cannotWrite = WhyItCannotBeWritten(type, node) ?? WhyItsMembersHaveNoOrder(members);
        ImmutableArray<ByteFormatRefusal> refuses = cannotWrite is null
            ? [.. members.Select(member => RefusalOf(type, member, marker)).OfType<ByteFormatRefusal>()]
            : [ByteFormatRefusal.OfADeclaration(type.Name, node.Identifier.GetLocation(), cannotWrite)];
        if (refuses.Length > 0)
        {
            return (null, refuses);
        }

        var name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", "");

        return (
            (
                $"{name}.ByteFormat.g.cs",
                PartialTypeSource.Of(
                    type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
                    [.. node.AncestorsAndSelf().OfType<TypeDeclarationSyntax>().Select(PartialTypeSource.Header).Reverse()],
                    [.. WriteOf(type, members), "", .. ReadOf(type, members)])),
            []);
    }

    // The declaration is read from the source rather than from the symbol because PartialTypeSource.Header
    // repeats it verbatim: whatever the generated part cannot carry has to be refused here.
    private static string? WhyItCannotBeWritten(INamedTypeSymbol type, TypeDeclarationSyntax node)
    {
        if (type.IsRefLikeType)
        {
            return "it is a ref struct";
        }

        if (node.TypeParameterList is not null)
        {
            return "it is generic";
        }

        if (!node.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return "it is not partial, so the build has nowhere to write its Write and Read";
        }

        foreach (var around in node.Ancestors().OfType<TypeDeclarationSyntax>())
        {
            if (around.TypeParameterList is not null)
            {
                return $"the generic type '{around.Identifier.ValueText}' holds it";
            }

            if (!around.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                return $"the type '{around.Identifier.ValueText}' around it is not partial, "
                    + "so mark every type around a [ByteFormat] struct partial";
            }
        }

        // A parameter of a primary constructor that a member uses is kept by the compiler in a field no source
        // can name (seen as '<quantity>P' among the struct's members), so no generated code can write or set
        // it. A record's parameters are properties, and are written.
        return type.InstanceConstructors.Any(DeclaredOnAStruct)
            ? "it has a primary constructor, whose parameters can hold a value that no member shows"
            : null;
    }

    private static bool DeclaredOnAStruct(IMethodSymbol constructor) =>
        constructor.DeclaringSyntaxReferences.Any(declared => declared.GetSyntax() is StructDeclarationSyntax);

    // Declaration order is the format, and the parts of a partial struct have none between them (the
    // compiler's CS0282), so every member that holds a value has to sit in one part.
    private static string? WhyItsMembersHaveNoOrder(IFieldSymbol[] members) =>
        members.Select(PartOf).Distinct().Count() > 1
            ? "its members are declared in more than one of its parts, which have no order between them"
            : null;

    private static SyntaxNode? PartOf(IFieldSymbol member) =>
        (member.AssociatedSymbol ?? member).DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax()
            .FirstAncestorOrSelf<TypeDeclarationSyntax>();

    // One refusal a member: a type the format has no kind for is the first thing to put right, whether or
    // not the member could be set.
    private static ByteFormatRefusal? RefusalOf(INamedTypeSymbol type, IFieldSymbol member, INamedTypeSymbol? marker)
    {
        var declared = member.AssociatedSymbol ?? member;
        if (!HasAFixedSize(member.Type, marker))
        {
            return ByteFormatRefusal.OfAMemberType(type.Name, declared, member.Type);
        }

        // The generated reader sets every member in an object initializer, which reaches a private member and
        // an init accessor from inside the struct but neither a readonly field nor a property with no setter.
        return CanBeSet(member) ? null : ByteFormatRefusal.OfAMemberNotSet(type.Name, declared, member.Type);
    }

    private static bool CanBeSet(IFieldSymbol member) =>
        member.AssociatedSymbol is IPropertySymbol property ? property.SetMethod is not null : !member.IsReadOnly;

    private static bool HasAFixedSize(ITypeSymbol type, INamedTypeSymbol? marker) =>
        KindOfType.ContainsKey(Written(type)) || IsMarked(type, marker);

    // A struct that is itself marked is written and read through the two methods generated into it.
    private static bool IsMarked(ITypeSymbol type, INamedTypeSymbol? marker) =>
        type.TypeKind == TypeKind.Struct
        && type.GetAttributes().Any(
            attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, marker));

    // Declaration order is the format (work/m2-binary-format/questions.md, A16), so the members are written
    // in the order the compiler lists the struct's fields, which is the order the source declares them in.
    private static IEnumerable<string> WriteOf(INamedTypeSymbol type, IFieldSymbol[] members) =>
    [
        $"/// <summary>Writes every member of <paramref name=\"value\"/>, in the order {type.Name} declares them.</summary>",
        Inlined,
        $"public static void Write({Writer} writer, in {type.Name} value)",
        "{",
        .. members.Select(member => KindOfType.TryGetValue(Written(member.Type), out var kind)
            ? $"    writer.Write{kind}(value.{Named(member)});"
            : $"    {Written(member.Type)}.Write(writer, value.{Named(member)});"),
        "}",
    ];

    // Each read is handed the struct and the member it reads, so a refusal says which member the input went
    // wrong in; a marked struct inside this one names its own.
    private static IEnumerable<string> ReadOf(INamedTypeSymbol type, IFieldSymbol[] members) =>
    [
        $"/// <summary>Reads one {type.Name}, member by member in the order <c>Write</c> wrote them.</summary>",
        "/// <exception cref=\"global::Economicon.Core.ByteFormatException\">The input is cut short or holds a value no writer produces.</exception>",
        Inlined,
        $"public static {type.Name} Read(ref {Reader} reader)",
        "{",
        $"    return new {type.Name}",
        "    {",
        .. members.Select(member => KindOfType.TryGetValue(Written(member.Type), out var kind)
            ? $"        {Named(member)} = reader.Read{kind}(\"{type.Name}.{NameOf(member)}\"),"
            : $"        {Named(member)} = {Written(member.Type)}.Read(ref reader),"),
        "    };",
        "}",
    ];

    // Fully qualified, so the generated code names the type the declaration named whatever the file imports.
    private static string Written(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    // A member the author called after a keyword is declared with an @, and is named with one here.
    private static string Named(IFieldSymbol member) =>
        SyntaxFacts.GetKeywordKind(NameOf(member)) == SyntaxKind.None ? NameOf(member) : "@" + NameOf(member);

    // The field behind an auto-property has a name no source can write; it is reached through its property.
    private static string NameOf(IFieldSymbol member) => member.AssociatedSymbol?.Name ?? member.Name;
}
