// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One invariant as the world being built holds it: what its module declared, and which module declared it,
/// so a load error about the invariants can name the pack to blame.
/// </summary>
internal readonly struct InvariantRegistration(InvariantDeclaration declaration, NamespacedId module)
{
    internal InvariantDeclaration Declaration { get; } = declaration;

    internal NamespacedId Module { get; } = module;
}
