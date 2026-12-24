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
internal static partial class ViewModelSource
{
    private const string BoundView = "global::Economicon.UI.IBoundView";
    private const string Characters = "global::System.ReadOnlySpan<char>";
    private const string Kind = "global::Economicon.UI.BoundKind";
    private const string ColumnKind = "global::Economicon.UI.ColumnKind";
    private const string Rows = "global::Economicon.UI.RowSource";
    private const string FixedPoint = "global::Economicon.Core.Fixed64";

    // A name no bound member has. The widget that asked holds it and reports the name it could not bind,
    // which is why the lookup answers rather than throws.
    private const string NotFound = "-1";

    private const string OutOfRange =
        "/// <exception cref=\"global::System.ArgumentOutOfRangeException\">No bound property has that index.</exception>";

    /// <summary>
    /// What the generator makes of one marked class: the file to add, under its name, or the build errors to
    /// report.
    /// </summary>
    public static ViewModelMade Of(GeneratorAttributeSyntaxContext found)
    {
        // The attribute goes on classes only, so anything else is already the compiler's own error (CS0592).
        var type = (INamedTypeSymbol)found.TargetSymbol;
        var node = (TypeDeclarationSyntax)found.TargetNode;
        var declared = SourcePlace.Of(node.Identifier.GetLocation());

        if (WhyItCannotBeWrittenInto(node) is { } cannot)
        {
            return new ViewModelMade(
                type.Name, declared, null, [ViewModelRefusal.OfADeclaration(type.Name, declared, cannot)]);
        }

        var (properties, commands, refuses) = ViewModelMembers.Of(type, found.SemanticModel.Compilation);

        // A view model with a refused member gets no file at all: one holding a lookup that member is missing
        // from is what a screen would bind against and fail on while the game runs.
        if (refuses.Length > 0)
        {
            return new ViewModelMade(type.Name, declared, null, refuses);
        }

        var name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", "");

        // The view model itself is what carries the lookup, so it is the view model that implements the
        // interface a binder in Economicon.UI reaches it through. Only the innermost header takes the base
        // list: the partial types around it are repeated as they were written.
        var headers = node.AncestorsAndSelf()
            .OfType<TypeDeclarationSyntax>()
            .Select(PartialTypeSource.Header)
            .Reverse()
            .ToList();
        headers[headers.Count - 1] += $" : {BoundView}";

        return new ViewModelMade(
            type.Name,
            declared,
            (
                $"{name}.ViewModel.g.cs",
                PartialTypeSource.Of(
                    type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
                    headers,
                    Members(type, properties, commands))),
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

    private static List<string> Members(
        INamedTypeSymbol type, ImmutableArray<BoundProperty> properties, ImmutableArray<BoundCommand> commands)
    {
        var lines = new List<string>();
        Add(lines, properties.SelectMany(Held));

        foreach (var property in properties)
        {
            Add(lines, Implemented(property));
        }

        Add(lines, Named(type));
        Add(lines, NamesOf(properties));
        Add(lines, NamedOf("Property", "property", properties.Select(property => property.Name)));
        Add(lines, KindsOf(type, properties));
        Add(lines, ColumnsOf(type, properties));
        Add(lines, VersionsOf(type, properties));

        // A reader is written only for a kind this view model holds, so a widget asking for a kind the view
        // model has none of is a build error rather than a throw while the game runs.
        foreach (var kind in properties.Select(property => property.Kind).Distinct())
        {
            Add(lines, ReaderOf(type, properties, kind));
        }

        Add(lines, CommandNamesOf(commands));
        Add(lines, NamedOf("Command", "command", commands.Select(command => command.Name)));

        // The giver is written only for a view model that has a command, so a button bound to one that could
        // give nothing is a build error rather than a throw while the game runs.
        if (commands.Length > 0)
        {
            Add(lines, Giving(type, commands));
        }

        foreach (var property in properties.Where(property => property.Kind == BoundKind.Rows))
        {
            Add(lines, RowsHeldBy(property));
        }

        return lines;
    }

    // A blank line between members, and none before the first, after the last, or around a member a view
    // model with nothing of that kind has none of.
    private static void Add(List<string> lines, IEnumerable<string> member)
    {
        var written = member.ToArray();
        if (written.Length == 0)
        {
            return;
        }

        if (lines.Count > 0)
        {
            lines.Add("");
        }

        lines.AddRange(written);
    }

    private static IEnumerable<string> Held(BoundProperty property)
    {
        if (property.Kind == BoundKind.Rows)
        {
            return [$"private readonly {RowsClassOf(property)} {Value(property)} = new();"];
        }

        return
        [
            // Text starts empty, so a view model read before presentation has filled it lays out nothing.
            property.Kind == BoundKind.Text
                ? $"private {property.Declared} {Value(property)} = \"\";"
                : $"private {property.Declared} {Value(property)};",
            $"private int {Version(property)};",
        ];
    }

    private static IEnumerable<string> Implemented(BoundProperty property)
    {
        if (!property.Set)
        {
            return [$"{property.Modifiers} {property.Declared} {property.Member} => {Value(property)};"];
        }

        // The version moves only when the value is new, so a widget lays a value out again when it changed
        // and not once a frame. The count wraps rather than throwing: a widget compares it for inequality.
        var differs = property.Kind == BoundKind.Text
            ? $"!string.Equals({Value(property)}, value, global::System.StringComparison.Ordinal)"
            : $"{Value(property)} != value";

        return
        [
            $"{property.Modifiers} {property.Declared} {property.Member}",
            "{",
            $"    get => {Value(property)};",
            "    set",
            "    {",
            $"        if ({differs})",
            "        {",
            $"            {Value(property)} = value;",
            $"            {Version(property)} = unchecked({Version(property)} + 1);",
            "        }",
            "    }",
            "}",
        ];
    }

    private static IEnumerable<string> Named(INamedTypeSymbol type) =>
    [
        "/// <summary>The view model's own name, for a message about a name or a kind a screen could not bind.</summary>",
        $"public static string BoundViewName => \"{type.Name}\";",
    ];

    // One joined string rather than a list: the only reader is the message a failed binding throws, and a
    // string constant costs nothing to hold and nothing to read.
    private static IEnumerable<string> NamesOf(ImmutableArray<BoundProperty> properties) =>
    [
        "/// <summary>Its bound properties' names in index order, comma-separated, for such a message.</summary>",
        $"public static string BoundPropertyNames => \"{string.Join(", ", properties.Select(property => property.Name))}\";",
    ];

    private static IEnumerable<string> CommandNamesOf(ImmutableArray<BoundCommand> commands) =>
    [
        "/// <summary>Its bound commands' names in index order, comma-separated, for such a message.</summary>",
        $"public static string BoundCommandNames => \"{string.Join(", ", commands.Select(command => command.Name))}\";",
    ];

    // What a click on a bound button does: a switch over the index, so nothing is looked up by name and no
    // delegate is held per command.
    private static IEnumerable<string> Giving(INamedTypeSymbol type, ImmutableArray<BoundCommand> commands) =>
    [
        "/// <summary>Gives the bound command at <paramref name=\"command\"/>, which is what a click on a bound button does.</summary>",
        "/// <exception cref=\"global::System.ArgumentOutOfRangeException\">No bound command has that index.</exception>",
        "public void Give(int command)",
        "{",
        "    switch (command)",
        "    {",
        .. commands.SelectMany((command, index) => new[]
        {
            $"        case {index}:",
            $"            {command.Member}();",
            "            break;",
        }),
        "        default:",
        $"            throw {ThrownForCommand(type, commands.Length)};",
        "    }",
        "}",
    ];

    // A switch over string constants, which the compiler lowers to comparisons or to a hash-based jump table
    // (work/m5-data-binding/progress.md, T1's decision): a widget pays it once, when it binds.
    private static IEnumerable<string> NamedOf(string what, string found, IEnumerable<string> names) =>
    [
        $"/// <summary>The index of the bound {found} called <paramref name=\"name\"/>, or false and -1 for a name none has.</summary>",
        $"public static bool Try{what}Named(string name, out int {found})",
        "{",
        $"    {found} = name switch",
        "    {",
        .. names.Select((name, index) => $"        \"{name}\" => {index},"),
        $"        _ => {NotFound},",
        "    };",
        $"    return {found} >= 0;",
        "}",
    ];

    private static IEnumerable<string> KindsOf(INamedTypeSymbol type, ImmutableArray<BoundProperty> properties) =>
    [
        "/// <summary>The kind of value the bound property at <paramref name=\"property\"/> holds.</summary>",
        OutOfRange,
        $"public static {Kind} KindOf(int property)",
        "{",
        "    return property switch",
        "    {",
        .. properties.Select((property, index) => $"        {index} => {Kind}.{property.Kind},"),
        $"        _ => throw {ThrownFor(type, properties.Length)},",
        "    };",
        "}",
    ];

    // How many columns a list property's rows have, which a layout file's table is checked against before a
    // screen is ever built: a value property has none, and a table bound to one of those is already refused
    // by its kind.
    private static IEnumerable<string> ColumnsOf(
        INamedTypeSymbol type, ImmutableArray<BoundProperty> properties) =>
    [
        "/// <summary>",
        "/// How many columns the bound property at <paramref name=\"property\"/> holds a row of, or zero for",
        "/// a property that holds no rows at all.",
        "/// </summary>",
        OutOfRange,
        "public static int ColumnsOf(int property)",
        "{",
        "    return property switch",
        "    {",
        .. properties.Select((property, index) => $"        {index} => {property.Columns.Length},"),
        $"        _ => throw {ThrownFor(type, properties.Length)},",
        "    };",
        "}",
    ];

    private static IEnumerable<string> VersionsOf(INamedTypeSymbol type, ImmutableArray<BoundProperty> properties) =>
    [
        "/// <summary>",
        "/// How often the bound property at <paramref name=\"property\"/> has been set to a value other than",
        "/// the one it held. A widget lays its value out again when this moved.",
        "/// </summary>",
        OutOfRange,
        "public int VersionOf(int property)",
        "{",
        "    return property switch",
        "    {",
        .. properties.Select((property, index) => property.Kind == BoundKind.Rows

            // A list property is never set: a table over its rows reads which of them moved from the source.
            ? $"        {index} => 0,"
            : $"        {index} => {Version(property)},"),
        $"        _ => throw {ThrownFor(type, properties.Length)},",
        "    };",
        "}",
    ];

    // The read a widget makes every frame: a switch over the index, which is a jump table, and no string.
    private static IEnumerable<string> ReaderOf(
        INamedTypeSymbol type, ImmutableArray<BoundProperty> properties, BoundKind kind)
    {
        var read = Reads(kind);

        // A bound text widget holds a string, so the property reader answers the string itself where a row's
        // text column answers a span: handing the widget a span would cost an allocation on every change.
        var answers = kind == BoundKind.Text ? "string" : read.Type;

        return
        [
            $"/// <summary>{read.Summary}</summary>",
            OutOfRange,
            $"public {answers} {read.Method}(int property)",
            "{",
            "    return property switch",
            "    {",
            .. properties
                .Select((property, index) => (property, index))
                .Where(found => found.property.Kind == kind)
                .Select(found => $"        {found.index} => {Value(found.property)},"),
            $"        _ => throw {ThrownForKind(type, read.None)},",
            "    };",
            "}",
        ];
    }


    private static (string Method, string Type, string Summary, string None) Reads(BoundKind kind) => kind switch
    {
        BoundKind.Text => (
            "Text", Characters, "The characters the bound property at <paramref name=\"property\"/> holds right now.", "text"),
        BoundKind.Whole => (
            "Whole", "long", "The whole number the bound property at <paramref name=\"property\"/> holds right now.", "whole-number"),
        BoundKind.FixedPoint => (
            "FixedPoint", FixedPoint, "The fixed-point number the bound property at <paramref name=\"property\"/> holds right now.", "fixed-point"),
        BoundKind.Truth => (
            "Truth", "bool", "Whether the bound property at <paramref name=\"property\"/> is true right now.", "truth"),
        BoundKind.Rows => (
            "Rows", Rows, "The rows the bound property at <paramref name=\"property\"/> holds.", "list"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No reader is written for that kind."),
    };

    // An index comes from this type's own lookup, so one it does not have is a mistake in the code that binds
    // rather than anything a player or a pack did.
    private static string ThrownFor(INamedTypeSymbol type, int count) =>
        "new global::System.ArgumentOutOfRangeException(nameof(property), property, "
        + $"\"View model {type.Name} has {count} bound {(count == 1 ? "property" : "properties")}.\")";

    private static string ThrownForCommand(INamedTypeSymbol type, int count) =>
        "new global::System.ArgumentOutOfRangeException(nameof(command), command, "
        + $"\"View model {type.Name} has {count} bound {(count == 1 ? "command" : "commands")}.\")";

    private static string ThrownForKind(INamedTypeSymbol type, string none) =>
        "new global::System.ArgumentOutOfRangeException(nameof(property), property, "
        + $"\"View model {type.Name} has no {none} property at that index.\")";


    private static IEnumerable<string> Indented(IEnumerable<string> lines) =>
        lines.Select(line => line.Length == 0 ? line : "    " + line);

    // The @ a member named after a keyword is declared with belongs on the property, not inside a field name.
    private static string Value(BoundProperty property) => "_valueOf" + property.Member.TrimStart('@');

    private static string Version(BoundProperty property) => "_versionOf" + property.Member.TrimStart('@');
}
