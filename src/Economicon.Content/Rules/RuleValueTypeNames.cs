// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>The three types as an error message names them to a modder.</summary>
internal static class RuleValueTypeNames
{
    public static string Of(RuleValueType type) => type switch
    {
        RuleValueType.Fixed64 => "Fixed64",
        RuleValueType.Whole => "long",
        _ => "bool",
    };
}
