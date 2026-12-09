// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// The framework types ECON0105 asks about, found once per compilation because finding a type by name reads
/// metadata, together with the questions the rule puts to them: does this type carry a culture, does a value
/// of this type get formatted by one, and is this type a choice of culture that a call site makes.
/// </summary>
internal sealed class CultureTypes
{
    private const string TheInvariantOne = "InvariantCulture";
    private const string Ordinal = "Ordinal";
    private const string OrdinalIgnoringCase = "OrdinalIgnoreCase";

    private readonly INamedTypeSymbol? _formatProvider;
    private readonly INamedTypeSymbol? _formattable;
    private readonly INamedTypeSymbol? _culture;
    private readonly INamedTypeSymbol? _comparison;
    private readonly INamedTypeSymbol? _comparer;
    private readonly INamedTypeSymbol? _guid;

    private CultureTypes(Compilation compilation)
    {
        _formatProvider = compilation.GetTypeByMetadataName("System.IFormatProvider");
        _formattable = compilation.GetTypeByMetadataName("System.IFormattable");
        _culture = compilation.GetTypeByMetadataName("System.Globalization.CultureInfo");
        _comparison = compilation.GetTypeByMetadataName("System.StringComparison");
        _comparer = compilation.GetTypeByMetadataName("System.StringComparer");
        _guid = compilation.GetTypeByMetadataName("System.Guid");
    }

    /// <summary>The types as <paramref name="compilation"/> resolves them.</summary>
    public static CultureTypes In(Compilation compilation) => new(compilation);

    /// <summary>True when a value of <paramref name="type"/> is or carries a culture.</summary>
    public bool IsACulture(ITypeSymbol? type) => Is(type, _formatProvider);

    /// <summary>
    /// True when a culture decides how a value of <paramref name="type"/> is written.
    /// </summary>
    public bool IsFormattedByACulture(ITypeSymbol? type) =>
        type is not null && !this.IsWrittenTheSameEverywhere(type) && Is(type, _formattable);

    /// <summary>
    /// True when a value of <paramref name="type"/> is the same text in every culture: an enum member, a
    /// character, a <c>bool</c> or a <c>Guid</c>, the types the framework documents as ignoring the culture
    /// they are handed (which is why CA1305 leaves their <c>ToString</c> alone too).
    /// </summary>
    public bool IsWrittenTheSameEverywhere(ITypeSymbol? type) =>
        type is not null
        && (type.TypeKind == TypeKind.Enum
            || type.SpecialType is SpecialType.System_Char or SpecialType.System_Boolean
            || SymbolEqualityComparer.Default.Equals(type, _guid));

    /// <summary>
    /// The culture or comparison a static member stands for, when it is one the call site chose and not the
    /// invariant or ordinal one: <c>CultureInfo.CurrentCulture</c> and <c>StringComparison.InvariantCulture</c>
    /// are both such a choice, the second because a linguistic order comes from the Unicode library the OS
    /// ships. False when the member is not a choice of culture at all.
    /// </summary>
    public bool IsACultureOtherThanTheInvariantOne(ISymbol member)
    {
        if (!member.IsStatic)
        {
            return false;
        }

        var declaredOn = member.ContainingType;

        if (SymbolEqualityComparer.Default.Equals(declaredOn, _culture))
        {
            return !string.Equals(member.Name, TheInvariantOne, StringComparison.Ordinal);
        }

        return (SymbolEqualityComparer.Default.Equals(declaredOn, _comparison)
                || SymbolEqualityComparer.Default.Equals(declaredOn, _comparer))
            && !string.Equals(member.Name, Ordinal, StringComparison.Ordinal)
            && !string.Equals(member.Name, OrdinalIgnoringCase, StringComparison.Ordinal);
    }

    /// <summary>True when <paramref name="type"/> is <c>StringComparison</c>, the way text comparison is
    /// told which rules to use.</summary>
    public bool IsAComparison(ITypeSymbol? type) =>
        SymbolEqualityComparer.Default.Equals(type, _comparison);

    /// <summary>True when <paramref name="member"/> is the invariant culture itself.</summary>
    public bool IsTheInvariantCulture(ISymbol? member) =>
        member is not null
        && SymbolEqualityComparer.Default.Equals(member.ContainingType, _culture)
        && string.Equals(member.Name, TheInvariantOne, StringComparison.Ordinal);

    private static bool Is(ITypeSymbol? type, INamedTypeSymbol? wanted)
    {
        if (wanted is null || type is null)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(type, wanted))
        {
            return true;
        }

        foreach (var implemented in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(implemented, wanted))
            {
                return true;
            }
        }

        return false;
    }
}
