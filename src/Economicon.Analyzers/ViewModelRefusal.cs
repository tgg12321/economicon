// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// Why the view model generator will not write a marked class, as the build error it reports. A refusal is an
/// error rather than a warning because a screen that binds to a view model whose lookup was not written fails
/// with a message about a missing method instead of about the declaration that caused it, and a bound member
/// quietly left out of the lookup fails while the game runs, at the name a screen asked for.
/// A record of plain values, for the reason <see cref="SourcePlace"/> gives.
/// </summary>
internal sealed record ViewModelRefusal
{
    /// <summary>The category the view model refusals report under, so a build output groups them together.</summary>
    public const string Category = "ViewModel";

    /// <summary>A declaration the generator cannot write the by-name lookup into.</summary>
    public const string DeclarationId = "ECON0130";

    /// <summary>A bound property whose own declaration the generator cannot write.</summary>
    public const string PropertyDeclarationId = "ECON0131";

    /// <summary>A bound property of a type the lookup has no kind for.</summary>
    public const string PropertyTypeId = "ECON0132";

    /// <summary>A field of a bound list's row that no table column can show.</summary>
    public const string RowFieldId = "ECON0133";

    /// <summary>One name bound by two properties or by two commands.</summary>
    public const string NameTwiceId = "ECON0134";

    /// <summary>A view model in an assembly that holds simulation code.</summary>
    public const string SimTierId = "ECON0135";

    /// <summary>A bound command the build cannot give as the answer to a click.</summary>
    public const string CommandId = "ECON0136";

    /// <summary>A bound list whose row type gives the lookup no column it can read.</summary>
    public const string RowColumnsId = "ECON0137";

    /// <summary>A field of a bound list's row that the generated lookup cannot reach.</summary>
    public const string UnreachableRowFieldId = "ECON0138";

    private static readonly DiagnosticDescriptor Declaration = Describe(
        DeclarationId,
        "A [ViewModel] class's declaration is not one the build can write into",
        "The by-name lookup of view model '{0}' cannot be written: {1}. A [ViewModel] class is declared "
        + "'partial class Name', with every type around it partial too.");

    private static readonly DiagnosticDescriptor PropertyDeclaration = Describe(
        PropertyDeclarationId,
        "A [Bound] property's declaration is not one the build can write",
        "View model '{0}' binds '{1}', which the build cannot write: {2}. A bound value is declared "
        + "'public partial <type> Name {{ get; set; }}' and a bound list 'public partial RowsOf<TRow> Name "
        + "{{ get; }}', with no body: the build writes the part that holds the value and moves its change "
        + "version when a screen sets it.");

    private static readonly DiagnosticDescriptor PropertyType = Describe(
        PropertyTypeId,
        "A [Bound] property is of a type the by-name lookup has no kind for",
        "View model '{0}' binds '{1}' of type '{2}', which the lookup has no kind for: a bound property is a "
        + "string, a long, a bool, a Fixed64, or a RowsOf<TRow> for a list. Convert anything else where the "
        + "view model is filled, so a screen reads a kind it can lay out.");

    private static readonly DiagnosticDescriptor RowField = Describe(
        RowFieldId,
        "A [Bound] list's row holds a field no table column can show",
        "Row '{0}' holds '{1}' of type '{2}', which no table column can show: a row's field is a long, a "
        + "Fixed64 or a CellWords, one column each in the order they are declared. A row is copied as plain "
        + "bytes, so a column of text says its characters as 'public CellWords Name;' and the rows are filled "
        + "with CellWords.Of(name); convert anything else where the rows are filled.");

    private static readonly DiagnosticDescriptor NameTwice = Describe(
        NameTwiceId,
        "A [ViewModel] class binds one name twice",
        "View model '{0}' binds the name '{1}' twice, again on '{2}': a screen binds by name, so each bound "
        + "property has a name of its own and so does each bound command. Give one of them another name with "
        + "[Bound(\"name\")].");

    private static readonly DiagnosticDescriptor SimTier = Describe(
        SimTierId,
        "A [ViewModel] class is in an assembly that holds simulation code",
        "View model '{0}' is in an assembly with simulation tier {1}: a view model lives on the frame thread, "
        + "holds what the simulation published, and is never saved or hashed. Move it to an assembly that "
        + "sets no EconomiconSimTier.");

    private static readonly DiagnosticDescriptor Command = Describe(
        CommandId,
        "A [Bound] method is not one the build can give as a command",
        "View model '{0}' binds the command '{1}', which the build cannot give: {2}. A bound command is "
        + "declared 'public void Name()': a click gives it by index and nothing comes back, because what the "
        + "simulation makes of an order reaches the screen through a publication.");

    private static readonly DiagnosticDescriptor RowColumns = Describe(
        RowColumnsId,
        "A [Bound] list's row gives the lookup no column it can read",
        "View model '{0}' binds the list '{1}' over row '{2}', which gives the lookup no column it can read: "
        + "a column is a field of the row, of type long, Fixed64 or CellWords, one column each in the order "
        + "they are declared. A property is not a column, because the build reads a row's columns by field; "
        + "declare each of them as 'public long Name;'.");

    private static readonly DiagnosticDescriptor UnreachableRowField = Describe(
        UnreachableRowFieldId,
        "A [Bound] list's row holds a field the lookup cannot read",
        "Row '{0}' holds '{1}', which view model '{2}' cannot read: a row's columns are read from the class "
        + "the list is bound on, so each column is a field that class can reach. Make it 'public long Name;', "
        + "or leave it out of the row.");

    private ViewModelRefusal(
        DiagnosticDescriptor rule, SourcePlace where, string type, string about, string of)
    {
        _rule = rule;
        _where = where;
        _type = type;
        _about = about;
        _of = of;
    }

    private readonly DiagnosticDescriptor _rule;
    private readonly SourcePlace _where;
    private readonly string _type;
    private readonly string _about;
    private readonly string _of;

    /// <summary><paramref name="because"/> says what about the declaration cannot be written into.</summary>
    public static ViewModelRefusal OfADeclaration(string type, SourcePlace where, string because) =>
        new(Declaration, where, type, because, "");

    /// <summary><paramref name="because"/> says what about the property's own declaration cannot be written.</summary>
    public static ViewModelRefusal OfAPropertyDeclaration(string type, ISymbol property, string because) =>
        new(PropertyDeclaration, SourcePlace.Of(property), type, property.Name, because);

    /// <summary>A bound property of a type with no kind, named with its type.</summary>
    public static ViewModelRefusal OfAPropertyType(string type, ISymbol property, ITypeSymbol of) =>
        new(PropertyType, SourcePlace.Of(property), type, property.Name, of.ToDisplayString());

    /// <summary>A field of a row that no column can show, named with its type.</summary>
    public static ViewModelRefusal OfARowField(string row, ISymbol field, ITypeSymbol of) =>
        new(RowField, SourcePlace.Of(field), row, field.Name, of.ToDisplayString());

    /// <summary>
    /// A bound list whose row type has no column the lookup can read, reported where the list itself is
    /// declared: the row type is what its author gave it, and no one field of the row is what to fix.
    /// </summary>
    public static ViewModelRefusal OfARowWithNoColumn(string type, ISymbol property, ITypeSymbol row) =>
        new(RowColumns, SourcePlace.Of(property), type, property.Name, row.Name);

    /// <summary>A row field of a column's type that the generated lookup cannot reach from the view model.</summary>
    public static ViewModelRefusal OfAnUnreachableRowField(string type, string row, ISymbol field) =>
        new(UnreachableRowField, SourcePlace.Of(field), row, field.Name, type);

    /// <summary>The second member to bind <paramref name="name"/>, which is where the error points.</summary>
    public static ViewModelRefusal OfANameTwice(string type, ISymbol member, string name) =>
        new(NameTwice, SourcePlace.Of(member), type, name, member.Name);

    /// <summary><paramref name="because"/> says what about the method cannot be given as a command.</summary>
    public static ViewModelRefusal OfACommand(string type, ISymbol method, string because) =>
        new(Command, SourcePlace.Of(method), type, method.Name, because);

    /// <summary>A view model the tier of its assembly turns away, whatever else it is.</summary>
    public static ViewModelRefusal OfASimTier(string type, SourcePlace where, string tier) =>
        new(SimTier, where, type, tier, "");

    /// <summary>The build error, ready to report.</summary>
    public Diagnostic AsDiagnostic() =>
        Diagnostic.Create(_rule, _where.AsLocation(), _type, _about, _of);

    private static DiagnosticDescriptor Describe(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
