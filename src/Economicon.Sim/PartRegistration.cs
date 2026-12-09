// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One part as the world being built holds it: the part itself and the module that added it, which is the
/// module a load error the part reports names.
/// </summary>
internal readonly struct PartRegistration(IWorldPart part, NamespacedId module)
{
    internal IWorldPart Part { get; } = part;

    internal NamespacedId Module { get; } = module;
}
