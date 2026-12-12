// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.Json.Serialization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>One engine assembly and the determinism tier the build stamped on it (none for a non-simulation one).</summary>
internal sealed record EngineAssembly(string Name, SimTier? Tier)
{
    /// <summary>
    /// Whether this is a presentation assembly: the window, input and drawing, which carry no tier and take
    /// no part in a simulation (design section 5). Left out of the JSON where it is false, so a headless
    /// assembly's line reads as it did before presentation existed.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Presentation { get; init; }

    /// <summary>
    /// Describes the assembly that holds <paramref name="anchor"/>. Engine assemblies are reached through a type
    /// they define, never looked up by name: trimming and NativeAOT keep only what the compiler can see used.
    /// </summary>
    public static EngineAssembly Holding(Type anchor)
    {
        var assembly = anchor.Assembly;
        var name = assembly.GetName().Name ?? throw new InvalidOperationException($"The assembly of {anchor} has no name.");
        return new EngineAssembly(name, assembly.GetCustomAttribute<SimAssemblyAttribute>()?.Tier);
    }

    /// <summary>
    /// Describes the presentation assembly that holds <paramref name="anchor"/>. Naming it loads the managed
    /// assembly, so the anchor is a type whose own code calls nothing of the library behind it: a verb that
    /// does not render must not load SDL (<c>SdlStaysUnloadedTests</c>).
    /// </summary>
    public static EngineAssembly OfPresentationHolding(Type anchor) => Holding(anchor) with { Presentation = true };
}
