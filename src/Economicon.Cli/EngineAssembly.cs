// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>One engine assembly and the determinism tier the build stamped on it (none for a non-simulation one).</summary>
internal sealed record EngineAssembly(string Name, SimTier? Tier)
{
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
}
