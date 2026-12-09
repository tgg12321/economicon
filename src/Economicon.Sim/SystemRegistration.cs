// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One system as the world being built holds it: what its module declared, and which module declared it, so
/// every load error about the schedule can name the pack to blame.
/// </summary>
internal readonly struct SystemRegistration(SystemDeclaration declaration, NamespacedId module)
{
    internal SystemDeclaration Declaration { get; } = declaration;

    internal NamespacedId Module { get; } = module;
}
