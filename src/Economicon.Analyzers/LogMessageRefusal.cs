// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// Why the log generator will not write a declaration, as the build error it reports. A refusal is an error
/// rather than a warning because the alternative is a log method that silently writes the wrong line, or no
/// line at all, and because the partial method it leaves unimplemented would fail the build anyway with a
/// message that says nothing about logging.
/// </summary>
internal sealed class LogMessageRefusal
{
    /// <summary>The category the three refusals report under, so a build output groups them together.</summary>
    public const string Category = "Logging";

    /// <summary>A value parameter of a type a log line cannot hold.</summary>
    public const string ValueId = "ECON0110";

    /// <summary>A declaration the generator cannot write an implementation for.</summary>
    public const string DeclarationId = "ECON0111";

    /// <summary>A template that does not match the method's values, or that the typed call refuses.</summary>
    public const string TemplateId = "ECON0112";

    private static readonly DiagnosticDescriptor Value = Describe(
        ValueId,
        "A log method's value is of a type a log line cannot hold",
        "Log method '{0}' takes '{1}' of type '{2}', which a log line cannot hold: a value has to convert to "
        + "Economicon.Core.LogValue, which takes integers and strings. Pass it as a long or a string.");

    private static readonly DiagnosticDescriptor Declaration = Describe(
        DeclarationId,
        "A log method's declaration is not one the build can write",
        "Log method '{0}' cannot be written: {1}. A log method is declared "
        + "'static partial void Name(JsonLinesLogger logger, ...)' with one value parameter per template hole.");

    private static readonly DiagnosticDescriptor Template = Describe(
        TemplateId,
        "A log method's template does not match its values",
        "Log method '{0}' has the template \"{1}\", which {2}. A template is text with one {{Name}} hole per "
        + "value parameter; escaped braces, formats and alignments are not taken.");

    private LogMessageRefusal(DiagnosticDescriptor rule, Location where, object?[] said)
    {
        _rule = rule;
        _where = where;
        _said = said;
    }

    private readonly DiagnosticDescriptor _rule;
    private readonly Location _where;
    private readonly object?[] _said;

    /// <summary>A value parameter of a type no log line can hold, named with its type.</summary>
    public static LogMessageRefusal OfAValue(string method, IParameterSymbol parameter) =>
        new(
            Value,
            parameter.Locations.Length > 0 ? parameter.Locations[0] : Location.None,
            [method, parameter.Name, parameter.Type.ToDisplayString()]);

    /// <summary><paramref name="because"/> says what about the declaration cannot be written.</summary>
    public static LogMessageRefusal OfADeclaration(string method, Location where, string because) =>
        new(Declaration, where, [method, because]);

    /// <summary><paramref name="because"/> says what is wrong with the template.</summary>
    public static LogMessageRefusal OfATemplate(string method, Location where, string template, string because) =>
        new(Template, where, [method, template, because]);

    /// <summary>The build error, ready to report.</summary>
    public Diagnostic AsDiagnostic() => Diagnostic.Create(_rule, _where, _said);

    private static DiagnosticDescriptor Describe(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
