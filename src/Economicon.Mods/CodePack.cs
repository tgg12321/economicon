// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

namespace Economicon.Mods;

/// <summary>
/// One pack of a run that carries code, as a load left it: which pack it is and what became of each assembly
/// it names. This is what a game shows a player who is starting a run with mods.
/// </summary>
/// <param name="Id">The pack's ID, as its own manifest declares it.</param>
/// <param name="Version">The pack's version.</param>
/// <param name="Assemblies">Its assemblies, in the order its manifest names them.</param>
/// <param name="Hashed">
/// Every file of this pack whose bytes became an assembly, hashed, by path: the assemblies the manifest named
/// and the private libraries its code turned out to need, which no manifest names. Sorted by path, so neither
/// the file system's order nor which thread asked for a file first can move it. An assembly the load skipped
/// is not here: a headless host never opens a presentation assembly's file, so there are no bytes of it to
/// hash.
/// </param>
public readonly record struct CodePack(
    string Id,
    PackVersion Version,
    ImmutableArray<CodeAssembly> Assemblies,
    ImmutableArray<HashedAssembly> Hashed);
