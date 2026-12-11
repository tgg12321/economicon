// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// One engine assembly, the determinism tier the build stamped on it (none for a non-simulation one), and
/// whether it is a presentation assembly - one of those design section 3 keeps apart from the headless
/// engine, which a simulation never reaches.
/// </summary>
internal sealed record EngineAssembly(string Name, SimTier? Tier, bool Presentation)
{
    /// <summary>
    /// Describes the headless assembly that holds <paramref name="anchor"/>. Engine assemblies are reached
    /// through a type they define, never looked up by name: trimming and NativeAOT keep only what the
    /// compiler can see used.
    /// </summary>
    public static EngineAssembly Holding(Type anchor) => Describe(anchor, presentation: false);

    /// <summary>
    /// Describes the presentation assembly that holds <paramref name="anchor"/>. The anchor is a type whose
    /// own code calls nothing of the library behind the assembly, so a verb that does not draw never loads
    /// one.
    /// </summary>
    public static EngineAssembly OfPresentationHolding(Type anchor) => Describe(anchor, presentation: true);

    private static EngineAssembly Describe(Type anchor, bool presentation)
    {
        var assembly = anchor.Assembly;
        var name = assembly.GetName().Name ?? throw new InvalidOperationException($"The assembly of {anchor} has no name.");
        return new EngineAssembly(name, assembly.GetCustomAttribute<SimAssemblyAttribute>()?.Tier, presentation);
    }
}
