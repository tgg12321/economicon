// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Mods;

/// <summary>
/// One module an assembly declares: the name its declaration gave it, and a way to make it. The name is the
/// declared type's own, and it is what a fault has to name the module by when making it is what failed: a
/// module that was never made has no identity to be named by.
/// </summary>
/// <param name="Name">The declared type's full name, as the assembly that declared it reports it.</param>
/// <param name="New">
/// Makes a new module on each call, so a caller can read a module's identity and still register a fresh one
/// into a world.
/// </param>
public readonly record struct DeclaredModule(string Name, Func<IModule> New);
