// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// Whether a member sits inside a type a generator outside the engine declared, which nobody in the assembly
/// can change. Such a type carries <c>[GeneratedCode]</c> with a string tool name other than <c>Economicon</c>
/// or a name starting with <c>Economicon.</c> (ordinal comparison). Engine tool names and missing or non-string
/// names leave the type checked. Two rules ask: ECON0102 of the statics a serializer context holds, and
/// ECON0105 of the exception messages it formats (work/m3-defs-binding/questions.md, Q1).
/// </summary>
internal sealed class ToolsOwnType
{
    private readonly INamedTypeSymbol? _generatedCode;

    private ToolsOwnType(Compilation compilation) =>
        _generatedCode = compilation.GetTypeByMetadataName("System.CodeDom.Compiler.GeneratedCodeAttribute");

    /// <summary>The attribute as <paramref name="compilation"/> resolves it.</summary>
    public static ToolsOwnType In(Compilation compilation) => new(compilation);

    /// <summary>
    /// True when <paramref name="member"/> is declared inside a type an outside tool wrote, at any depth of nesting.
    /// </summary>
    public bool Declares(ISymbol? member)
    {
        if (_generatedCode is null)
        {
            return false;
        }

        for (var type = member?.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.GetAttributes().Any(
                attribute =>
                    SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, _generatedCode)
                    && attribute.ConstructorArguments.Length > 0
                    && attribute.ConstructorArguments[0].Value is string toolName
                    && !string.Equals(toolName, "Economicon", StringComparison.Ordinal)
                    && !toolName.StartsWith("Economicon.", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }
}
