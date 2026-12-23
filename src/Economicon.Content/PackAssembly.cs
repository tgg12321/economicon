// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One assembly a manifest says its pack carries: where in the pack the file is, and which half of the engine
/// it runs in. The place is what a fault about this assembly points the modder at - the pack holding no such
/// file, a path that leaves the pack, or an assembly built against another engine.
/// </summary>
/// <param name="Path">The assembly's path inside the pack, relative to the pack root.</param>
/// <param name="Runs">Which half of the engine the assembly runs in.</param>
/// <param name="Where">The manifest, and the line and column, this entry's path was written at.</param>
public readonly record struct PackAssembly(string Path, PackAssemblyRuns Runs, ContentLocation Where);
