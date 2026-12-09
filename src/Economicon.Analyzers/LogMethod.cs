// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Economicon.Analyzers;

/// <summary>
/// One attributed log method, read down to the text the generator writes. Everything here is a string, so
/// nothing a compilation owns is held between runs of the generator.
/// </summary>
internal sealed class LogMethod(
    string file,
    string? space,
    ImmutableArray<string> types,
    string declaration,
    string logger,
    string level,
    string template,
    ImmutableArray<string> values)
{
    /// <summary>The file the generator asks the compiler for: one per type that declares log methods.</summary>
    public string File { get; } = file;

    /// <summary>The namespace the declaring type sits in, or null when it sits in none.</summary>
    public string? Namespace { get; } = space;

    /// <summary>The declarations of the types around the method, outermost first.</summary>
    public ImmutableArray<string> Types { get; } = types;

    /// <summary>The method's own declaration, down to its parameter list.</summary>
    public string Declaration { get; } = declaration;

    /// <summary>The name of the parameter the line is written to.</summary>
    public string Logger { get; } = logger;

    /// <summary>The level, fully qualified, as the generated call names it.</summary>
    public string Level { get; } = level;

    /// <summary>The template, as the C# literal the generated call holds.</summary>
    public string Template { get; } = template;

    /// <summary>The names of the parameters the template's holes take, in order.</summary>
    public ImmutableArray<string> Values { get; } = values;

    private const string LoggerType = "Economicon.Core.JsonLinesLogger";
    private const string ValueType = "Economicon.Core.LogValue";
    private const string LevelType = "global::Microsoft.Extensions.Logging.LogLevel";

    // The level that means "write nothing": a log method declared at it could never write a line, so it is
    // a mistake in the declaration rather than a choice (JsonLinesLog.IsEnabled).
    private const string NoLevel = "None";

    // Fully qualified, so a generated signature cannot bind to a different type than the declaration did,
    // and with the nullable annotations the declaration carries, which a partial method's two parts must
    // agree on. The generated file sets no #nullable directive, so it is read in the project's own setting,
    // the one the declaration was read in.
    private static readonly SymbolDisplayFormat AsWritten = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>
    /// What the generator makes of one attributed method: the call to write, or the refusals to report.
    /// </summary>
    public static (LogMethod? Writes, ImmutableArray<LogMessageRefusal> Refuses) Read(
        GeneratorAttributeSyntaxContext found)
    {
        var compilation = found.SemanticModel.Compilation;
        if (found.TargetSymbol is not IMethodSymbol method
            || found.TargetNode is not MethodDeclarationSyntax node)
        {
            return Refusing(LogMessageRefusal.OfADeclaration(
                found.TargetSymbol.Name,
                found.TargetNode.GetLocation(),
                "it is not a method of a type"));
        }

        var cannotWrite = WhyItCannotBeWritten(method, node, compilation);
        if (cannotWrite is not null)
        {
            return Refusing(
                LogMessageRefusal.OfADeclaration(method.Name, node.Identifier.GetLocation(), cannotWrite));
        }

        var values = method.Parameters.RemoveAt(0);
        var refuses = values
            .Where(value => !ALogLineCanHold(value, compilation))
            .Select(value => LogMessageRefusal.OfAValue(method.Name, value))
            .ToImmutableArray();

        return refuses.Length > 0 ? (null, refuses) : ReadTheMessage(found, method, node, values);
    }

    // The level and the template live on the attribute rather than in the declaration, so a refusal here
    // points at the attribute and not at the method's name.
    private static (LogMethod?, ImmutableArray<LogMessageRefusal>) ReadTheMessage(
        GeneratorAttributeSyntaxContext found,
        IMethodSymbol method,
        MethodDeclarationSyntax node,
        ImmutableArray<IParameterSymbol> values)
    {
        var attribute = found.Attributes[0];
        var at = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation()
            ?? node.Identifier.GetLocation();

        // Half-written source reaches a generator on every keystroke in an editor, and an attribute whose
        // arguments do not bind yet arrives with none: reading them would throw and the build would blame
        // the generator rather than the line being typed.
        if (attribute.ConstructorArguments.Length != 2)
        {
            return Refusing(LogMessageRefusal.OfADeclaration(
                method.Name, at, "its attribute gives no level and message"));
        }

        var level = EnumMemberName.Of(attribute.ConstructorArguments[0]);
        if (level is null || string.Equals(level, NoLevel, StringComparison.Ordinal))
        {
            return Refusing(LogMessageRefusal.OfADeclaration(
                method.Name,
                at,
                level is null
                    ? "its level is not one of the levels a line is written at"
                    : $"its level is {NoLevel}, which writes nothing"));
        }

        if (attribute.ConstructorArguments[1].Value is not string template)
        {
            return Refusing(LogMessageRefusal.OfADeclaration(method.Name, at, "it has no template"));
        }

        var holes = LogTemplateHoles.Count(template);
        if (holes is null)
        {
            return Refusing(LogMessageRefusal.OfATemplate(
                method.Name, at, template, "holds more than text and {Name} holes"));
        }

        return holes == values.Length
            ? (Writing(method, node, level, template, values), [])
            : Refusing(LogMessageRefusal.OfATemplate(
                method.Name,
                at,
                template,
                $"has {holes} holes against the method's {values.Length} values"));
    }

    private static (LogMethod?, ImmutableArray<LogMessageRefusal>) Refusing(LogMessageRefusal refusal) =>
        (null, [refusal]);

    private static LogMethod Writing(
        IMethodSymbol method,
        MethodDeclarationSyntax node,
        string level,
        string template,
        ImmutableArray<IParameterSymbol> values)
    {
        var type = method.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

        return new LogMethod(
            file: $"{type.Replace("global::", "")}.LogMessages.g.cs",
            space: method.ContainingNamespace.IsGlobalNamespace
                ? null
                : method.ContainingNamespace.ToDisplayString(),
            types: [.. node.Ancestors().OfType<TypeDeclarationSyntax>().Select(Header).Reverse()],
            declaration: $"{node.Modifiers} void {method.Name}({Parameters(method)})",
            logger: Named(method.Parameters[0]),
            level: $"{LevelType}.{level}",
            template: SymbolDisplay.FormatLiteral(template, quote: true),
            values: [.. values.Select(Named)]);
    }

    // The enclosing type's own declaration, repeated from the source rather than rebuilt from the symbol, so
    // the generated part cannot disagree with the written one over a modifier or a kind.
    private static string Header(TypeDeclarationSyntax type)
    {
        var keyword = type is RecordDeclarationSyntax { ClassOrStructKeyword.RawKind: not 0 } record
            ? $"{record.Keyword.ValueText} {record.ClassOrStructKeyword.ValueText}"
            : type.Keyword.ValueText;

        return $"{type.Modifiers} {keyword} {type.Identifier.ValueText}";
    }

    private static string Parameters(IMethodSymbol method) =>
        string.Join(", ", method.Parameters.Select(Declare));

    private static string Declare(IParameterSymbol parameter) =>
        $"{parameter.Type.ToDisplayString(AsWritten)} {Named(parameter)}";

    // Every name is written with an @ so that a parameter the author called after a keyword still compiles.
    private static string Named(IParameterSymbol parameter) => $"@{parameter.Name}";

    private static string? WhyItCannotBeWritten(
        IMethodSymbol method, MethodDeclarationSyntax node, Compilation compilation)
    {
        if (!method.IsStatic)
        {
            return "it is not static, so it has no logger to write to";
        }

        if (!node.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return "it is not partial, so the build has no declaration to implement";
        }

        if (!method.IsPartialDefinition || method.PartialImplementationPart is not null)
        {
            return "it already has an implementation";
        }

        if (!method.ReturnsVoid)
        {
            return "it does not return void";
        }

        if (method.IsExtensionMethod)
        {
            return "it is an extension method";
        }

        return method.IsGenericMethod ? "it is generic" : WhereItSitsOrWhatItTakes(method, node, compilation);
    }

    // The rest of the declaration: the types around the method, and the parameters it takes. The types are
    // read from the declaration rather than from the symbol because Header repeats that declaration verbatim:
    // whatever the generated part cannot carry has to be refused here, and nothing else.
    private static string? WhereItSitsOrWhatItTakes(
        IMethodSymbol method, MethodDeclarationSyntax node, Compilation compilation)
    {
        foreach (var type in node.Ancestors().OfType<TypeDeclarationSyntax>())
        {
            if (type.TypeParameterList is not null)
            {
                return $"the generic type '{type.Identifier.ValueText}' holds it";
            }

            // Only the type immediately around a partial method has to be partial, so an outer one that is
            // not compiles here and would be declared a second time by the generated part.
            if (!type.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                return $"the type '{type.Identifier.ValueText}' around it is not partial, "
                    + "so mark every type around a log method partial";
            }
        }

        var logger = compilation.GetTypeByMetadataName(LoggerType);
        if (logger is null
            || method.Parameters.Length == 0
            || !SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, logger))
        {
            return $"its first parameter is not a {LoggerType}";
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.RefKind != RefKind.None || parameter.IsParams)
            {
                return $"'{parameter.Name}' is passed by reference or as params";
            }
        }

        return null;
    }

    // What a log line can hold is exactly what converts to LogValue on its own, which the compiler is asked
    // rather than told: a value the generated call would have to cast is a value the author has to convert.
    private static bool ALogLineCanHold(IParameterSymbol value, Compilation compilation)
    {
        var holds = compilation.GetTypeByMetadataName(ValueType);

        return holds is not null && compilation.ClassifyCommonConversion(value.Type, holds).IsImplicit;
    }
}
