// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Mods;

/// <summary>
/// What one loaded presentation assembly declares it brings: a way to make each of its screens, or the
/// refusal that says why nothing can be made from it. Reading the declaration resolves the types the mod
/// named, so this is the first step that touches a pack's own presentation types.
/// </summary>
/// <param name="Screens">
/// One entry per screens type the assembly declares, in the order it declared them, each with the name the
/// declaration gave it and a way to make it.
/// </param>
/// <param name="Error">The refusal, or <see langword="null"/> when the declaration can be used.</param>
public readonly record struct PackScreensDeclaration(
    IReadOnlyList<DeclaredScreens> Screens,
    ContentError? Error)
{
    public bool Ok => Error is null;
}
