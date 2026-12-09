// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// The determinism tier of the assembly being compiled, read from the <c>[SimAssembly]</c> stamp that
/// quality/Economicon.props writes on every project that sets <c>&lt;EconomiconSimTier&gt;</c>. The stamp is
/// the one source of truth for the tier: the engine reads it at run time, and these rules read it at build
/// time, so a project cannot be simulation code to one and not to the other.
/// </summary>
public static class SimTierOfAssembly
{
    private const string StampAttribute = "Economicon.Core.SimAssemblyAttribute";

    /// <summary>
    /// The tier's name as the project wrote it (<c>"L"</c> or <c>"A"</c>), or null when the assembly carries
    /// no stamp and so is not simulation code.
    /// </summary>
    public static string? Of(Compilation compilation)
    {
        var stamp = compilation.GetTypeByMetadataName(StampAttribute);
        if (stamp is null)
        {
            return null;
        }

        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, stamp)
                || attribute.ConstructorArguments.Length != 1)
            {
                continue;
            }

            return EnumMemberName.Of(attribute.ConstructorArguments[0]);
        }

        return null;
    }
}
