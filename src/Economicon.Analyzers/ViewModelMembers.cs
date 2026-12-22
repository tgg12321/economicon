// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Economicon.Analyzers;

/// <summary>
/// The bound members of one marked view model, in declaration order. Only strings and enums leave here, so
/// nothing a compilation owns is held between runs of the generator.
/// </summary>
internal static class ViewModelMembers
{
    private const string Bound = "Economicon.UI.BoundAttribute";
    private const string FixedPoint = "Economicon.Core.Fixed64";
    private const string Ui = "Economicon.UI";
    private const string RowsOf = "RowsOf`1";

    // The declared type is written out fully qualified, because the generated file carries no using
    // directives; its nullable annotation comes along so the two parts of the property agree.
    private static readonly SymbolDisplayFormat Declaration =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>
    /// The bound properties and the names of the bound commands. Declaration order is the index: an index
    /// never leaves the build it was made in, because a widget resolves a name through this lookup against
    /// the same generated source it reads values from, so the stable key is the name.
    /// </summary>
    public static (ImmutableArray<BoundProperty> Properties, ImmutableArray<string> Commands) Of(
        INamedTypeSymbol type)
    {
        var properties = ImmutableArray.CreateBuilder<BoundProperty>();
        var commands = ImmutableArray.CreateBuilder<string>();

        foreach (var member in type.GetMembers())
        {
            if (NameBoundTo(member) is not { } name)
            {
                continue;
            }

            if (member is IMethodSymbol)
            {
                commands.Add(name);
            }
            else if (member is IPropertySymbol property && Read(property, name) is { } read)
            {
                properties.Add(read);
            }
        }

        return (properties.ToImmutable(), commands.ToImmutable());
    }

    // The attribute's own name wins outright, so a view model publishes exactly one name per member.
    private static string? NameBoundTo(ISymbol member)
    {
        foreach (var attribute in member.GetAttributes())
        {
            if (!string.Equals(attribute.AttributeClass?.ToDisplayString(), Bound, StringComparison.Ordinal))
            {
                continue;
            }

            var given = attribute.ConstructorArguments.Length == 1
                ? attribute.ConstructorArguments[0].Value as string
                : null;

            return given ?? member.Name;
        }

        return null;
    }

    private static BoundProperty? Read(IPropertySymbol property, string name)
    {
        // A partial property has one declaration while the generator runs, because the implementing part is
        // what the generator is about to write. T3 reports a bound property the generator cannot write; until
        // then one that is not partial, or whose type has no kind, is left out so that the rest still builds.
        if (property.DeclaringSyntaxReferences.Length != 1
            || property.DeclaringSyntaxReferences[0].GetSyntax() is not PropertyDeclarationSyntax declared
            || !declared.Modifiers.Any(SyntaxKind.PartialKeyword)
            || KindOf(property.Type) is not { } kind)
        {
            return null;
        }

        var row = kind == BoundKind.Rows ? ((INamedTypeSymbol)property.Type).TypeArguments[0] : null;

        return new BoundProperty(
            name,
            Named(property),
            string.Join(" ", declared.Modifiers.Select(modifier => modifier.Text)),
            property.Type.ToDisplayString(Declaration),
            property.SetMethod is not null,
            kind,
            row?.ToDisplayString(Declaration),
            row is null ? [] : ColumnsOf(row));
    }

    // A row is a plain struct, so it can hold no text; a field of any other type has no column kind yet and
    // is left out of the columns, which T3 turns into a report.
    private static ImmutableArray<BoundColumn> ColumnsOf(ITypeSymbol row) =>
    [
        .. row.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(field => !field.IsStatic && !field.IsImplicitlyDeclared)
            .Select(field => (Field: Named(field), Kind: KindOf(field.Type)))
            .Where(column => column.Kind is BoundKind.Whole or BoundKind.FixedPoint)
            .Select(column => new BoundColumn(column.Field, column.Kind!.Value)),
    ];

    private static BoundKind? KindOf(ITypeSymbol declared) => declared switch
    {
        { SpecialType: SpecialType.System_String } => BoundKind.Text,
        { SpecialType: SpecialType.System_Int64 } => BoundKind.Whole,
        { SpecialType: SpecialType.System_Boolean } => BoundKind.Truth,
        INamedTypeSymbol named when IsFixedPoint(named) => BoundKind.FixedPoint,
        INamedTypeSymbol named when IsRows(named) => BoundKind.Rows,
        _ => null,
    };

    private static bool IsFixedPoint(INamedTypeSymbol named) =>
        string.Equals(named.ToDisplayString(), FixedPoint, StringComparison.Ordinal);

    // Matched by metadata name so that renaming the type parameter of RowsOf cannot quietly stop this from
    // recognising a list property.
    private static bool IsRows(INamedTypeSymbol named) =>
        string.Equals(named.MetadataName, RowsOf, StringComparison.Ordinal)
        && string.Equals(named.ContainingNamespace.ToDisplayString(), Ui, StringComparison.Ordinal);

    // A member the author called after a keyword is declared with an @, and is named with one here.
    private static string Named(ISymbol member) =>
        SyntaxFacts.GetKeywordKind(member.Name) == SyntaxKind.None ? member.Name : "@" + member.Name;
}
