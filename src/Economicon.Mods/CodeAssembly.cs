// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Mods;

/// <summary>
/// One assembly a code pack names, as a load left it: what the manifest said about it, the tier its stamp
/// reports, and whether the load took it or left it alone.
/// </summary>
/// <param name="Path">The assembly's path inside the pack, as its manifest names it.</param>
/// <param name="Runs">Which half of the engine the manifest says it runs in.</param>
/// <param name="Tier">
/// The determinism tier its stamp reports, which only a loaded assembly has: null when it was skipped.
/// </param>
/// <param name="Skipped">
/// Why the load left it alone, in words a modder can read, or <see langword="null"/> when it was loaded.
/// </param>
public readonly record struct CodeAssembly(string Path, PackAssemblyRuns Runs, SimTier? Tier, string? Skipped)
{
    /// <summary>Whether this assembly was loaded. A skipped assembly's file was never opened.</summary>
    public bool Loaded => Skipped is null;
}
