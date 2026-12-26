// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Economicon.Analyzers;

/// <summary>
/// The bound members of one marked view model, in declaration order, and what it refuses. Only strings,
/// enums and plain values leave here, so nothing a compilation owns is held between runs of the generator.
/// </summary>
internal static class ViewModelMembers
{
    private const string Bound = "Economicon.UI.BoundAttribute";
    private const string FixedPoint = "Economicon.Core.Fixed64";
    private const string CellWords = "Economicon.UI.CellWords";
    private const string Ui = "Economicon.UI";
    private const string RowsOf = "RowsOf`1";

    // The declared type is written out fully qualified, because the generated file carries no using
    // directives; its nullable annotation comes along so the two parts of the property agree.
    private static readonly SymbolDisplayFormat Declaration =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>
    /// The bound properties, the names of the bound commands, and the build errors the view model's members
    /// earn. Declaration order is the index: an index never leaves the build it was made in, because a widget
    /// resolves a name through this lookup against the same generated source it reads values from, so the
    /// stable key is the name.
    /// </summary>
    public static (
        ImmutableArray<BoundProperty> Properties,
        ImmutableArray<BoundCommand> Commands,
        ImmutableArray<ViewModelRefusal> Refuses) Of(INamedTypeSymbol type, Compilation compilation)
    {
        var properties = ImmutableArray.CreateBuilder<BoundProperty>();
        var commands = ImmutableArray.CreateBuilder<BoundCommand>();
        var refuses = ImmutableArray.CreateBuilder<ViewModelRefusal>();

        // Properties and commands are looked up apart, so each has its own set of names and one name may
        // belong to a property and to a command at once.
        var propertyNames = new HashSet<string>(StringComparer.Ordinal);
        var commandNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var member in type.GetMembers())
        {
            if (NameBoundTo(member) is not { } name)
            {
                continue;
            }

            if (!(member is IMethodSymbol ? commandNames : propertyNames).Add(name))
            {
                refuses.Add(ViewModelRefusal.OfANameTwice(type.Name, member, name));
            }
            else if (member is IMethodSymbol method)
            {
                if (WhyItCannotBeGiven(method) is { } cannot)
                {
                    refuses.Add(ViewModelRefusal.OfACommand(type.Name, method, cannot));
                }
                else
                {
                    commands.Add(new BoundCommand(name, Named(member)));
                }
            }
            else if (member is IPropertySymbol property
                && Read(type, property, name, compilation, refuses) is { } read)
            {
                properties.Add(read);
            }
        }

        return (properties.ToImmutable(), commands.ToImmutable(), refuses.ToImmutable());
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

    // The generated giver calls the method by name and hands it nothing, so anything a call of that shape
    // would not compile against is refused here rather than left to the compiler to report inside generated
    // code, where the line it points at is not one the author wrote.
    private static string? WhyItCannotBeGiven(IMethodSymbol method)
    {
        if (method.Parameters.Length > 0)
        {
            return "it takes arguments, and a click has none to give: read what the command needs off the "
                + "view model itself";
        }

        if (!method.ReturnsVoid)
        {
            return "it answers a value, and nothing reads what a click answered";
        }

        if (method.IsStatic)
        {
            return "it is static, and a command is given to the view model a screen bound";
        }

        return method.IsGenericMethod ? "it is generic, so a click could not say which type to give it with" : null;
    }

    private static BoundProperty? Read(
        INamedTypeSymbol view,
        IPropertySymbol property,
        string name,
        Compilation compilation,
        ImmutableArray<ViewModelRefusal>.Builder refuses)
    {
        // The kind is read first, so a property of a type the lookup cannot hold is reported as that and not
        // as whatever its declaration would also have had to be.
        if (KindOf(property.Type) is not { } kind)
        {
            refuses.Add(ViewModelRefusal.OfAPropertyType(view.Name, property, property.Type));
            return null;
        }

        if (WhyItsValueCannotBeWritten(property, kind) is { } cannot)
        {
            refuses.Add(ViewModelRefusal.OfAPropertyDeclaration(view.Name, property, cannot));
            return null;
        }

        var declared = (PropertyDeclarationSyntax)property.DeclaringSyntaxReferences[0].GetSyntax();
        var row = kind == BoundKind.Rows ? ((INamedTypeSymbol)property.Type).TypeArguments[0] : null;
        var refusedBefore = refuses.Count;
        var columns = row is null
            ? ImmutableArray<BoundColumn>.Empty
            : ColumnsOf(row, view, compilation, refuses);

        // A list of no column lays out no cell and reports no row as moved, which is a dead table and no
        // error anywhere. A row whose own fields were refused just above already says which of them to fix.
        if (row is not null && columns.IsEmpty && refuses.Count == refusedBefore)
        {
            refuses.Add(ViewModelRefusal.OfARowWithNoColumn(view.Name, property, row));
            return null;
        }

        return new BoundProperty(
            name,
            Named(property),
            string.Join(" ", declared.Modifiers.Select(modifier => modifier.Text)),
            property.Type.ToDisplayString(Declaration),
            property.SetMethod is not null,
            kind,
            row?.ToDisplayString(Declaration),
            columns);
    }

    // The generated part holds the value and is the property's only implementation, so what it writes has to
    // be a declaration the author left for it: partial, written nowhere else, and with the accessors the kind
    // reads and fills.
    private static string? WhyItsValueCannotBeWritten(IPropertySymbol property, BoundKind kind)
    {
        if (property.PartialImplementationPart is not null || property.DeclaringSyntaxReferences.Length != 1)
        {
            return "its value is already written by hand in another part of the class";
        }

        if (property.DeclaringSyntaxReferences[0].GetSyntax() is not PropertyDeclarationSyntax declared
            || !declared.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return "it is not partial, so the build has nowhere to write the value it holds";
        }

        if (kind == BoundKind.Rows)
        {
            return property.SetMethod is null
                ? null
                : "it is a list, whose rows the build makes and holds, so it has no setter";
        }

        return property.GetMethod is not null && property.SetMethod is not null
            ? null
            : "a bound value is read by a screen and filled by presentation, and this one has no "
                + (property.SetMethod is null ? "setter" : "getter");
    }

    // A row is a plain struct copied as bytes, so a column of text carries its characters inline as CellWords
    // rather than a string; every other field is one column of numbers, and a field of any other type is a
    // column a screen could not show. An auto-property's backing field is left out with every other
    // implicitly declared one, so a row that declares its columns as properties has no column at all, which
    // is what the caller refuses.
    private static ImmutableArray<BoundColumn> ColumnsOf(
        ITypeSymbol row,
        INamedTypeSymbol view,
        Compilation compilation,
        ImmutableArray<ViewModelRefusal>.Builder refuses)
    {
        var columns = ImmutableArray.CreateBuilder<BoundColumn>();

        foreach (var field in row.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsImplicitlyDeclared)
            {
                continue;
            }

            var kind = KindOfRowField(field.Type);
            if (kind is null)
            {
                refuses.Add(ViewModelRefusal.OfARowField(row.Name, field, field.Type));
            }
            else if (!compilation.IsSymbolAccessibleWithin(field, view))
            {
                // The generated rows class reads the field from inside the view model, so a field that class
                // cannot reach would be CS0122 in generated source, on a line its author never wrote.
                refuses.Add(ViewModelRefusal.OfAnUnreachableRowField(view.Name, row.Name, field));
            }
            else
            {
                columns.Add(new BoundColumn(Named(field), kind.Value));
            }
        }

        return columns.ToImmutable();
    }

    // The kinds a column of a row can be, which are not the kinds a bound value can be: a row carries text as
    // CellWords, and holds no truth and no list of its own.
    private static BoundKind? KindOfRowField(ITypeSymbol declared) => declared switch
    {
        { SpecialType: SpecialType.System_Int64 } => BoundKind.Whole,
        INamedTypeSymbol named when IsFixedPoint(named) => BoundKind.FixedPoint,
        INamedTypeSymbol named when IsCellWords(named) => BoundKind.Text,
        _ => null,
    };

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

    private static bool IsCellWords(INamedTypeSymbol named) =>
        string.Equals(named.ToDisplayString(), CellWords, StringComparison.Ordinal);

    // Matched by metadata name so that renaming the type parameter of RowsOf cannot quietly stop this from
    // recognising a list property.
    private static bool IsRows(INamedTypeSymbol named) =>
        string.Equals(named.MetadataName, RowsOf, StringComparison.Ordinal)
        && string.Equals(named.ContainingNamespace.ToDisplayString(), Ui, StringComparison.Ordinal);

    // A member the author called after a keyword is declared with an @, and is named with one here.
    private static string Named(ISymbol member) =>
        SyntaxFacts.GetKeywordKind(member.Name) == SyntaxKind.None ? member.Name : "@" + member.Name;
}
