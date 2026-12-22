// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Economicon.Analyzers;

/// <summary>
/// Why the view model generator will not write a marked class, as the build error it reports. A refusal is an
/// error rather than a warning because a screen that binds to a view model whose lookup was not written fails
/// with a message about a missing method instead of about the declaration that caused it.
/// A record of plain values, for the reason <see cref="ByteFormatRefusal"/> gives.
/// </summary>
internal sealed record ViewModelRefusal
{
    /// <summary>The category the view model refusals report under, so a build output groups them together.</summary>
    public const string Category = "ViewModel";

    /// <summary>A declaration the generator cannot write the by-name lookup into.</summary>
    public const string DeclarationId = "ECON0130";

    private static readonly DiagnosticDescriptor Declaration = Describe(
        DeclarationId,
        "A [ViewModel] class's declaration is not one the build can write into",
        "The by-name lookup of view model '{0}' cannot be written: {1}. A [ViewModel] class is declared "
        + "'partial class Name', with every type around it partial too.");

    private ViewModelRefusal(DiagnosticDescriptor rule, Location where, string type, string because)
    {
        _rule = rule;
        _path = where.SourceTree?.FilePath ?? "";
        _span = where.SourceSpan;
        _lines = where.GetLineSpan().Span;
        _type = type;
        _because = because;
    }

    private readonly DiagnosticDescriptor _rule;
    private readonly string _path;
    private readonly TextSpan _span;
    private readonly LinePositionSpan _lines;
    private readonly string _type;
    private readonly string _because;

    /// <summary><paramref name="because"/> says what about the declaration cannot be written into.</summary>
    public static ViewModelRefusal OfADeclaration(string type, Location where, string because) =>
        new(Declaration, where, type, because);

    /// <summary>The build error, ready to report.</summary>
    public Diagnostic AsDiagnostic() =>
        Diagnostic.Create(_rule, Location.Create(_path, _span, _lines), _type, _because);

    private static DiagnosticDescriptor Describe(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
