// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Economicon.Analyzers;

/// <summary>
/// One marked view model, read down to the file the generator adds to it. What leaves here is two strings,
/// so nothing a compilation owns is held between runs of the generator.
/// </summary>
internal static class ViewModelSource
{
    private const string Bound = "Economicon.UI.BoundAttribute";
    private const string Kind = "global::Economicon.UI.ColumnKind";

    // A name no bound member has. The widget that asked holds it and reports the name it could not bind,
    // which is why the lookup answers rather than throws.
    private const string NotFound = "-1";

    /// <summary>
    /// What the generator makes of one marked class: the file to add, under its name, or the refusal to
    /// report.
    /// </summary>
    public static ((string File, string Text)? Writes, ImmutableArray<ViewModelRefusal> Refuses) Of(
        GeneratorAttributeSyntaxContext found)
    {
        // The attribute goes on classes only, so anything else is already the compiler's own error (CS0592).
        if (found.TargetSymbol is not INamedTypeSymbol type || found.TargetNode is not TypeDeclarationSyntax node)
        {
            return (null, []);
        }

        if (WhyItCannotBeWrittenInto(node) is { } cannot)
        {
            return (null, [ViewModelRefusal.OfADeclaration(type.Name, node.Identifier.GetLocation(), cannot)]);
        }

        // Declaration order is the index. An index never leaves the build it was made in: a widget resolves
        // a name through this lookup against the same generated source it reads values from, so the stable
        // key is the name, and nothing depends on where in the order a member landed.
        var bound = type.GetMembers().Where(IsBound).ToArray();
        var properties = bound.OfType<IPropertySymbol>().Where(IsAWholeNumber).ToArray();
        var commands = bound.OfType<IMethodSymbol>().ToArray();
        var name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", "");

        return (
            (
                $"{name}.ViewModel.g.cs",
                PartialTypeSource.Of(
                    type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
                    [.. node.AncestorsAndSelf().OfType<TypeDeclarationSyntax>().Select(PartialTypeSource.Header).Reverse()],
                    [
                        .. NamedOf("Property", "property", properties),
                        "",
                        .. KindOf(type, properties),
                        "",
                        .. WholeOf(type, properties),
                        "",
                        .. NamedOf("Command", "command", commands),
                    ])),
            []);
    }

    // The declaration is read from the source rather than from the symbol because PartialTypeSource.Header
    // repeats it verbatim: whatever the generated part cannot carry has to be refused here.
    private static string? WhyItCannotBeWrittenInto(TypeDeclarationSyntax node)
    {
        if (node.TypeParameterList is not null)
        {
            return "it is generic, so one view model would have a lookup for every type it is built with";
        }

        if (!node.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return "it is not partial, so the build has nowhere to write its lookup";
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
                    + "so mark every type around a [ViewModel] class partial";
            }
        }

        return null;
    }

    // A switch over string constants, which the compiler lowers to comparisons or to a hash-based jump table
    // (work/m5-data-binding/progress.md, T1's decision): a widget pays it once, when it binds.
    private static IEnumerable<string> NamedOf(string what, string found, IReadOnlyList<ISymbol> members) =>
    [
        $"/// <summary>The index of the bound {found} called <paramref name=\"name\"/>, or false and -1 for a name none has.</summary>",
        $"public static bool Try{what}Named(string name, out int {found})",
        "{",
        $"    {found} = name switch",
        "    {",
        .. members.Select((member, index) => $"        \"{member.Name}\" => {index},"),
        $"        _ => {NotFound},",
        "    };",
        $"    return {found} >= 0;",
        "}",
    ];

    private static IEnumerable<string> KindOf(INamedTypeSymbol type, IPropertySymbol[] properties) =>
    [
        "/// <summary>The kind of value the bound property at <paramref name=\"property\"/> holds.</summary>",
        OutOfRange,
        $"public static {Kind} KindOf(int property)",
        "{",
        "    return property switch",
        "    {",
        .. properties.Select((_, index) => $"        {index} => {Kind}.Whole,"),
        $"        _ => throw {ThrownFor(type, "property", properties.Length)},",
        "    };",
        "}",
    ];

    // The read a widget makes every frame: a switch over the index, which is a jump table, and no string.
    private static IEnumerable<string> WholeOf(INamedTypeSymbol type, IPropertySymbol[] properties) =>
    [
        "/// <summary>The whole number the bound property at <paramref name=\"property\"/> holds right now.</summary>",
        OutOfRange,
        "public long Whole(int property)",
        "{",
        "    return property switch",
        "    {",
        .. properties.Select((member, index) => $"        {index} => {Named(member)},"),
        $"        _ => throw {ThrownFor(type, "property", properties.Length)},",
        "    };",
        "}",
    ];

    private const string OutOfRange =
        "/// <exception cref=\"global::System.ArgumentOutOfRangeException\">No bound property has that index.</exception>";

    // An index comes from this type's own lookup, so one it does not have is a mistake in the code that binds
    // rather than anything a player or a pack did.
    private static string ThrownFor(INamedTypeSymbol type, string found, int count) =>
        $"new global::System.ArgumentOutOfRangeException(nameof({found}), {found}, "
        + $"\"View model {type.Name} has {count} bound {(count == 1 ? "property" : "properties")}.\")";

    private static bool IsBound(ISymbol member) =>
        member.GetAttributes().Any(
            attribute => string.Equals(
                attribute.AttributeClass?.ToDisplayString(), Bound, StringComparison.Ordinal));

    // T1 reads whole numbers only; the other kinds and the refusal of a type with no kind are T2 and T3.
    private static bool IsAWholeNumber(IPropertySymbol property) => property.Type.SpecialType == SpecialType.System_Int64;

    // A member the author called after a keyword is declared with an @, and is named with one here.
    private static string Named(ISymbol member) =>
        SyntaxFacts.GetKeywordKind(member.Name) == SyntaxKind.None ? member.Name : "@" + member.Name;
}
