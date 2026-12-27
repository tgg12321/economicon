// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Sim;

/// <summary>
/// One publication as the world being built holds it: what its module declared and the module that declared
/// it, which is the module a load error about the publication names.
/// </summary>
internal readonly struct PublicationRegistration(PublicationDeclaration declaration, NamespacedId module)
{
    internal PublicationDeclaration Declaration { get; } = declaration;

    internal NamespacedId Module { get; } = module;
}
