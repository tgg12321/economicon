// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Economicon.Analyzers;

/// <summary>
/// Design section 9: writes the body of every method marked with Economicon.Core's <c>[LogMessage]</c>, as
/// one call to the engine's typed log call. An author declares the method and the message; the build writes
/// the call, so one way of logging costs no allocation on a tick path and a value no line can hold is a build
/// error rather than a line that reads wrong. It runs in every project these settings reach, tier or none:
/// a log method is not simulation code.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class LogMessageGenerator : IIncrementalGenerator
{
    private const string Attribute = "Economicon.Core.LogMessageAttribute";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Driven by the attribute rather than by walking syntax: the compiler indexes attribute names, so a
        // project with no log method pays nothing (Roslyn, docs/features/incremental-generators.md).
        var methods = context.SyntaxProvider.ForAttributeWithMetadataName(
            Attribute,
            // A local function can carry a method attribute too, and it is let through here so that it is
            // refused with a message rather than passed over in silence.
            static (node, _) => node is MethodDeclarationSyntax or LocalFunctionStatementSyntax,
            static (found, _) => LogMethod.Read(found));

        // Collected rather than written one at a time so that every log method of one type lands in one file:
        // two overloads of a name would otherwise ask the compiler for the same file twice. The input is a
        // handful of declarations per assembly, so collecting costs nothing worth a more divided pipeline.
        context.RegisterSourceOutput(methods.Collect(), static (output, read) => Write(output, read));
    }

    private static void Write(
        SourceProductionContext output,
        ImmutableArray<(LogMethod? Writes, ImmutableArray<LogMessageRefusal> Refuses)> read)
    {
        foreach (var refusal in read.SelectMany(method => method.Refuses))
        {
            output.ReportDiagnostic(refusal.AsDiagnostic());
        }

        foreach (var file in read.Select(method => method.Writes)
            .Where(method => method is not null)
            .GroupBy(method => method!.File, StringComparer.Ordinal))
        {
            output.AddSource(file.Key, SourceOf([.. file.Select(method => method!)]));
        }
    }

    private static string SourceOf(ImmutableArray<LogMethod> methods)
    {
        var lines = new List<string>();
        foreach (var method in methods)
        {
            if (lines.Count > 0)
            {
                lines.Add("");
            }

            lines.AddRange(LinesOf(method));
        }

        return PartialTypeSource.Of(methods[0].Namespace, methods[0].Types, lines);
    }

    private static string[] LinesOf(LogMethod method)
    {
        var values = method.Values.IsEmpty ? "" : ", " + string.Join(", ", method.Values);

        return
        [
            method.Declaration,
            "{",
            $"    {method.Logger}.Write({method.Level}, {method.Template}{values});",
            "}",
        ];
    }
}
