// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// One assembly of a code pack, as a load left it: what its manifest says about it, the tier its stamp
/// reports and whether this host took it or left it alone.
/// </summary>
/// <param name="Path">The assembly's path inside the pack.</param>
/// <param name="Runs">
/// The half of the engine it runs in, under the word a manifest writes for it, which a tool reading this
/// output matches on.
/// </param>
/// <param name="Tier">
/// The determinism tier stamped on the assembly, which only an assembly that was loaded has: null for one
/// this host left alone, because nothing read its file.
/// </param>
/// <param name="Loaded">Whether this host loaded it.</param>
/// <param name="Skipped">Why it was left alone, in words a modder can read, or null when it was loaded.</param>
internal sealed record CodeAssemblyListed(string Path, string Runs, SimTier? Tier, bool Loaded, string? Skipped);
