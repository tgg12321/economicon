// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// The name of the enum member an attribute argument holds. An enum argument arrives as its underlying
/// number, and the name is what a message should say and what generated source should write, so the member
/// whose constant matches has to be looked up.
/// </summary>
internal static class EnumMemberName
{
    /// <summary>
    /// The member of <paramref name="argument"/>'s enum type whose constant is its value, or null when the
    /// argument is not an enum value or is a number no member has (a cast such as <c>(LogLevel)99</c>).
    /// </summary>
    public static string? Of(TypedConstant argument)
    {
        if (argument.Type is not INamedTypeSymbol { TypeKind: TypeKind.Enum } type || argument.Value is null)
        {
            return null;
        }

        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol { HasConstantValue: true } field
                && Equals(field.ConstantValue, argument.Value))
            {
                return field.Name;
            }
        }

        return null;
    }
}
