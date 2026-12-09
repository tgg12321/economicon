// SPDX-License-Identifier: AGPL-3.0-only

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
    /// The file to add for one marked struct, under its name, or null when the struct holds a member the
    /// byte format has no fixed-size kind for.
    /// </summary>
    public static (string File, string Text)? Of(GeneratorAttributeSyntaxContext found)
    {
        if (found.TargetSymbol is not INamedTypeSymbol { TypeKind: TypeKind.Struct } type
            || found.TargetNode is not TypeDeclarationSyntax node)
        {
            return null;
        }

        var marker = found.Attributes[0].AttributeClass;
        var members = type.GetMembers().OfType<IFieldSymbol>().Where(field => !field.IsStatic).ToArray();
        if (members.Any(member => !HasAFixedSize(member.Type, marker)))
        {
            return null;
        }

        var name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", "");

        return (
            $"{name}.ByteFormat.g.cs",
            PartialTypeSource.Of(
                type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
                [.. node.AncestorsAndSelf().OfType<TypeDeclarationSyntax>().Select(PartialTypeSource.Header).Reverse()],
                [.. WriteOf(type, members), "", .. ReadOf(type, members)]));
    }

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
