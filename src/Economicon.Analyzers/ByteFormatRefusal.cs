// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Economicon.Analyzers;

/// <summary>
/// Why the byte format generator will not write a marked struct, as the build error it reports. A refusal is
/// an error rather than a warning because the alternative is a format that leaves part of a value out of its
/// bytes, or generated code that fails to compile with a message that says nothing about the byte format.
/// A record of plain values: where the error points is held as a path and two spans rather than as the
/// compiler's own location, which holds the syntax tree it was read from, so an edit elsewhere leaves a
/// refusal equal to the one before it and nothing of an old compilation is kept alive.
/// </summary>
internal sealed record ByteFormatRefusal
{
    /// <summary>The category the three refusals report under, so a build output groups them together.</summary>
    public const string Category = "ByteFormat";

    /// <summary>A member of a type the byte format has no fixed-size kind for.</summary>
    public const string MemberTypeId = "ECON0120";

    /// <summary>A member the generated reader cannot set.</summary>
    public const string MemberNotSetId = "ECON0121";

    /// <summary>A declaration the generator cannot write a writer and a reader into.</summary>
    public const string DeclarationId = "ECON0122";

    private static readonly DiagnosticDescriptor MemberType = Describe(
        MemberTypeId,
        "A [ByteFormat] struct's member is of a type with no fixed size in the byte format",
        "Struct '{0}' holds '{1}' of type '{2}', which the byte format has no fixed-size kind for: a member is "
        + "an integer of 8 to 64 bits, a bool, a Fixed64, an EntityId or another [ByteFormat] struct. "
        + "Text, IDs and lists are written by hand with ByteWriter and ByteReader.");

    private static readonly DiagnosticDescriptor MemberNotSet = Describe(
        MemberNotSetId,
        "A [ByteFormat] struct's member cannot be set by the generated reader",
        "Struct '{0}' holds '{1}' of type '{2}', which the generated Read cannot set: it is a readonly field "
        + "or a property with no setter. Drop 'readonly', or give the property a 'set' or 'init' accessor.");

    private static readonly DiagnosticDescriptor Declaration = Describe(
        DeclarationId,
        "A [ByteFormat] struct's declaration is not one the build can write into",
        "The byte format of struct '{0}' cannot be written: {1}. A [ByteFormat] struct is declared "
        + "'partial struct Name' or 'partial record struct Name', with every member that holds a value in "
        + "one part.");

    private ByteFormatRefusal(DiagnosticDescriptor rule, Location where, string type, string about, string of)
    {
        _rule = rule;
        _path = where.SourceTree?.FilePath ?? "";
        _span = where.SourceSpan;
        _lines = where.GetLineSpan().Span;
        _type = type;
        _about = about;
        _of = of;
    }

    private readonly DiagnosticDescriptor _rule;
    private readonly string _path;
    private readonly TextSpan _span;
    private readonly LinePositionSpan _lines;
    private readonly string _type;
    private readonly string _about;
    private readonly string _of;

    /// <summary>A member of a type with no fixed-size kind, named with its type.</summary>
    public static ByteFormatRefusal OfAMemberType(string type, ISymbol member, ITypeSymbol of) =>
        new(MemberType, Declared(member), type, member.Name, of.ToDisplayString());

    /// <summary>A member no object initializer can set, named with its type.</summary>
    public static ByteFormatRefusal OfAMemberNotSet(string type, ISymbol member, ITypeSymbol of) =>
        new(MemberNotSet, Declared(member), type, member.Name, of.ToDisplayString());

    /// <summary><paramref name="because"/> says what about the declaration cannot be written into.</summary>
    public static ByteFormatRefusal OfADeclaration(string type, Location where, string because) =>
        new(Declaration, where, type, because, "");

    /// <summary>The build error, ready to report.</summary>
    public Diagnostic AsDiagnostic() =>
        Diagnostic.Create(_rule, Location.Create(_path, _span, _lines), _type, _about, _of);

    private static Location Declared(ISymbol member) =>
        member.Locations.Length > 0 ? member.Locations[0] : Location.None;

    private static DiagnosticDescriptor Describe(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
