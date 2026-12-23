// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Mods;

/// <summary>
/// One file of a pack whose bytes became an assembly, with a hash over exactly the bytes that were loaded.
/// A mod's ID and version are what its modder wrote down; this is what actually ran, so two builds of one
/// mod under one version are told apart by it.
/// </summary>
/// <param name="Path">The file's path inside the pack, which is what a difference names.</param>
/// <param name="Hash">
/// The hash of the loaded bytes (<see cref="Economicon.Sim.StateHash"/>), the same number on every machine
/// for the same file.
/// </param>
public readonly record struct HashedAssembly(string Path, ulong Hash);
