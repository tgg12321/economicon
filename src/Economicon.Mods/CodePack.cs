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
public readonly record struct CodePack(string Id, PackVersion Version, ImmutableArray<CodeAssembly> Assemblies);
