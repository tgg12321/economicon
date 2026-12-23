// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Mods;

/// <summary>
/// What one loaded assembly declares it brings: a way to make each of its modules, or the refusal that says
/// why nothing can be made from it. Reading the declaration resolves the types the mod named, so this is the
/// first step that touches a pack's own types and nothing before it does.
/// </summary>
/// <param name="Modules">
/// One entry per module the assembly declares, in the order it declared them, each with the name the
/// declaration gave it and a way to make it.
/// </param>
/// <param name="Error">The refusal, or <see langword="null"/> when the declaration can be used.</param>
public readonly record struct PackModuleDeclaration(IReadOnlyList<DeclaredModule> Modules, ContentError? Error)
{
    public bool Ok => Error is null;
}
