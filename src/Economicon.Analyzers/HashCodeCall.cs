// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Economicon.Analyzers;

/// <summary>
/// What ECON0104 makes of one call: whether it takes a hash code the simulation cannot rely on, and in what
/// words. The hash of an integer, a character, a <c>bool</c> or an enum member is arithmetic over the value
/// itself and is the same number in every process, which is what <c>Fixed64</c> and <c>EntityId</c> hash;
/// every other hash the framework either documents as unstable or does not document at all, so it is reported
/// by name rather than passed over (workflow doc: handle what the repo uses, fail clearly on the rest).
/// </summary>
internal static class HashCodeCall
{
    private const string HashOfAValue = "GetHashCode";
    private const string TheFrameworksCombiner = "System.HashCode";

    /// <summary>What a call takes a hash of, in the words of a report, or null when it takes none.</summary>
    public static string? FindingIn(IInvocationOperation call) =>
        Finding(call.TargetMethod, call.Instance?.Type, TypeOfTheOnlyArgument(call));

    /// <summary>The same for a hash method handed on as a delegate rather than called here.</summary>
    public static string? FindingIn(IMethodReferenceOperation reference) =>
        reference.Member is IMethodSymbol method ? Finding(method, reference.Instance?.Type, null) : null;

    private static string? Finding(IMethodSymbol method, ITypeSymbol? receiver, ITypeSymbol? hashed)
    {
        // System.HashCode's own documentation: it "uses a statically initialized random seed", so its values
        // are "only deterministic within the scope of an operating system process". Every member of it
        // carries that seed, so naming the type is the whole check.
        if (string.Equals(
            method.ContainingType?.ToDisplayString(), TheFrameworksCombiner, StringComparison.Ordinal))
        {
            return $"HashCode.{method.Name} is called, whose seed is new in every process";
        }

        if (!string.Equals(method.Name, HashOfAValue, StringComparison.Ordinal))
        {
            return null;
        }

        // A comparer's GetHashCode takes the value as its argument, so what was hashed is the argument's
        // type rather than the comparer's: StringComparer.Ordinal hashes a string, randomized seed and all.
        if (method.Parameters.Length == 1)
        {
            return $"A comparer is asked for the hash code of {Described(hashed)}";
        }

        var hashedType = receiver ?? method.ContainingType;

        return hashedType is null ? null : FindingInTheHashOf(hashedType);
    }

    private static string? FindingInTheHashOf(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return "The hash code of a string is taken";
        }

        if (IsTheSameNumberInEveryProcess(type))
        {
            return null;
        }

        var name = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

        return type.IsReferenceType
            ? $"The hash code of {name}, an object, is taken"
            : $"The hash code of {name} is taken, a type whose hash the framework does not document as a "
                + "function of its value";
    }

    // The hash of these is arithmetic over the value and nothing else. A pointer-sized integer is left out
    // on purpose: its width, and so its hash, differs between a 32-bit and a 64-bit machine.
    private static bool IsTheSameNumberInEveryProcess(ITypeSymbol type) =>
        type.TypeKind == TypeKind.Enum
        || type.SpecialType is SpecialType.System_Boolean
            or SpecialType.System_Char
            or SpecialType.System_SByte
            or SpecialType.System_Byte
            or SpecialType.System_Int16
            or SpecialType.System_UInt16
            or SpecialType.System_Int32
            or SpecialType.System_UInt32
            or SpecialType.System_Int64
            or SpecialType.System_UInt64;

    private static string Described(ITypeSymbol? type) => type switch
    {
        null => "a value",
        { SpecialType: SpecialType.System_String } => "a string",
        _ => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
    };

    private static ITypeSymbol? TypeOfTheOnlyArgument(IInvocationOperation call) =>
        call.Arguments.Length == 1 ? call.Arguments[0].Value.Type : null;
}
