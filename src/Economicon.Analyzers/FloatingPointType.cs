// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// Which types count as floating point for ECON0100: the IEEE-754 binary types, wherever one is mentioned -
/// on its own, as an array's element, a pointer's target or a type argument, so <c>double[]</c>,
/// <c>List&lt;double&gt;</c> and <c>double?</c> are all floating-point state.
/// </summary>
internal sealed class FloatingPointType
{
    // Half is binary16 and carries the same hazard as float and double, so leaving it out would be a hole the
    // rule cannot see rather than a boundary it reports. decimal is not one of these: its arithmetic is
    // base-10 and specified by the language, which is why src/Economicon.Core/ChromeTrace.cs uses one to
    // scale a tick count without a float.
    private const string BinaryHalf = "System.Half";

    private readonly INamedTypeSymbol? _half;

    private FloatingPointType(INamedTypeSymbol? half) => _half = half;

    /// <summary>The floating-point types as the compilation being analysed knows them.</summary>
    public static FloatingPointType In(Compilation compilation) =>
        new(compilation.GetTypeByMetadataName(BinaryHalf));

    /// <summary>Whether <paramref name="type"/> is a floating-point type or is written in terms of one.</summary>
    public bool Mentions(ITypeSymbol? type) => type switch
    {
        IArrayTypeSymbol array => this.Mentions(array.ElementType),
        IPointerTypeSymbol pointer => this.Mentions(pointer.PointedAtType),
        INamedTypeSymbol named => this.IsOne(named) || named.TypeArguments.Any(this.Mentions),
        _ => false,
    };

    /// <summary>The type as a message should say it: <c>double</c>, <c>double[]</c>, <c>List&lt;double&gt;</c>.</summary>
    public static string Name(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    private bool IsOne(INamedTypeSymbol type) =>
        type.SpecialType is SpecialType.System_Single or SpecialType.System_Double
        || SymbolEqualityComparer.Default.Equals(type, _half);
}
