// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Economicon.Analyzers;

/// <summary>
/// What ECON0105 makes of one call, in three questions. Does it name a culture other than the invariant one?
/// Does it compare text by a language's rules, which is what the <c>string</c> members that take a string and
/// no <c>StringComparison</c> do by default? Is it a call whose own overload set offers a culture that this
/// call did not pass? The last is the mechanism Microsoft's own CA1304 and CA1305 use - "a call is made to a
/// method that has an overload that accepts an IFormatProvider argument, and that overload isn't called" -
/// which is why it needs no list of formatting methods to maintain.
/// </summary>
internal static class CultureDependentCall
{
    // The string members that ask a language how text compares when no StringComparison is passed. Equals,
    // Contains, Replace, Split and the equality operator are ordinal by default and are not here; the
    // overloads of these that search for a character rather than a string are ordinal too, and are left out
    // below ("Best practices for comparing strings in .NET").
    private static readonly string[] ComparedByALanguage =
        ["Compare", "CompareTo", "IndexOf", "LastIndexOf", "StartsWith", "EndsWith"];

    // The ones that need a string in the call to be linguistic at all; Compare and CompareTo are linguistic
    // in every overload that takes no StringComparison, including the one taking an object.
    private static readonly string[] OnlyWhenASubstringIsSearchedFor =
        ["IndexOf", "LastIndexOf", "StartsWith", "EndsWith"];

    // ToString of these is the same text in every culture: the framework documents the culture it is handed
    // as ignored (CA1305 lists Boolean, Char and Guid for the same reason).
    private static readonly SpecialType[] WrittenTheSameEverywhere =
        [SpecialType.System_Boolean, SpecialType.System_Char];

    private static readonly SymbolDisplayFormat Called = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        memberOptions: SymbolDisplayMemberOptions.IncludeContainingType
            | SymbolDisplayMemberOptions.IncludeParameters,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    /// <summary>What the call does with a culture, in the words of a report, or null when it does nothing.</summary>
    public static string? FindingIn(IInvocationOperation call, CultureTypes types)
    {
        var method = call.TargetMethod;

        if (FindingInANamedCulture(method, types) is { } named)
        {
            return named;
        }

        if (ComparesByALanguage(method))
        {
            return $"'{method.ToDisplayString(Called)}' compares text by a language's rules";
        }

        return LacksTheCultureAnOverloadOffers(method, types)
            ? $"'{method.ToDisplayString(Called)}' is called without a culture"
            : null;
    }

    /// <summary>The same for a culture made at the call site rather than named.</summary>
    public static string? FindingIn(IObjectCreationOperation made, CultureTypes types) =>
        types.IsACulture(made.Type) ? $"A {made.Type?.Name} is made for a named language" : null;

    /// <summary>The same for a culture or comparison named by reading a static member.</summary>
    public static string? FindingInANamedCulture(ISymbol member, CultureTypes types) =>
        types.IsACultureOtherThanTheInvariantOne(member)
            ? $"'{member.ToDisplayString(Called)}' is named"
            : null;

    private static bool ComparesByALanguage(IMethodSymbol method)
    {
        if (method.ContainingType?.SpecialType != SpecialType.System_String
            || !Holds(ComparedByALanguage, method.Name)
            || method.Parameters.Any(IsAComparison))
        {
            return false;
        }

        return !Holds(OnlyWhenASubstringIsSearchedFor, method.Name)
            || method.Parameters.Any(IsAString);
    }

    // The CA1305 mechanism: an overload of the same name takes everything this call passes and a culture
    // besides. An overload the framework has marked obsolete is not one to call - that is how an enum's
    // ToString, whose culture is ignored and whose culture-taking overloads are obsolete, reports nothing.
    private static bool LacksTheCultureAnOverloadOffers(IMethodSymbol method, CultureTypes types)
    {
        if (method.ContainingType is null
            || IsWrittenTheSameEverywhere(method)
            || method.Parameters.Any(parameter => types.IsACulture(parameter.Type)))
        {
            return false;
        }

        foreach (var member in method.ContainingType.GetMembers(method.Name))
        {
            if (member is IMethodSymbol overload
                && overload.GetAttributes().All(IsNotObsolete)
                && AddsOnlyACulture(overload, method, types))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AddsOnlyACulture(IMethodSymbol overload, IMethodSymbol method, CultureTypes types)
    {
        if (overload.Parameters.Length != method.Parameters.Length + 1)
        {
            return false;
        }

        var culture = -1;

        for (var i = 0; i < overload.Parameters.Length; i++)
        {
            if (culture < 0 && types.IsACulture(overload.Parameters[i].Type))
            {
                culture = i;
                continue;
            }

            var mine = i - (culture < 0 ? 0 : 1);
            if (mine >= method.Parameters.Length
                || !SymbolEqualityComparer.Default.Equals(
                    overload.Parameters[i].Type, method.Parameters[mine].Type))
            {
                return false;
            }
        }

        return culture >= 0;
    }

    private static bool IsWrittenTheSameEverywhere(IMethodSymbol method) =>
        method.ContainingType is { } type
        && (Array.IndexOf(WrittenTheSameEverywhere, type.SpecialType) >= 0
            || string.Equals(type.ToDisplayString(), "System.Guid", StringComparison.Ordinal));

    private static bool IsNotObsolete(AttributeData attribute) =>
        !string.Equals(attribute.AttributeClass?.Name, "ObsoleteAttribute", StringComparison.Ordinal);

    private static bool IsAComparison(IParameterSymbol parameter) =>
        string.Equals(parameter.Type.Name, "StringComparison", StringComparison.Ordinal);

    private static bool IsAString(IParameterSymbol parameter) =>
        parameter.Type.SpecialType == SpecialType.System_String;

    private static bool Holds(string[] names, string name) => Array.IndexOf(names, name) >= 0;
}
