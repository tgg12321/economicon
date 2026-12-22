// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Mods;

/// <summary>
/// What one loaded assembly declares it brings: a way to make each of its modules, or the refusal that says
/// why nothing can be made from it. Reading the declaration resolves the types the mod named, so this is the
/// first step that touches a pack's own types and nothing before it does.
/// </summary>
/// <param name="Modules">
/// One factory per module the assembly declares, in the order it declared them. Each call makes a new module,
/// so a caller can read a module's identity and still register a fresh one into a world.
/// </param>
/// <param name="Error">The refusal, or <see langword="null"/> when the declaration can be used.</param>
public readonly record struct PackModuleDeclaration(IReadOnlyList<Func<IModule>> Modules, ContentError? Error)
{
    public bool Ok => Error is null;
}
