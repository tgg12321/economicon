// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An action or a command type as the world being built holds its identity: the ID it was registered under
/// and the module that registered it, which is what a load error about a shared ID names.
/// </summary>
internal readonly struct CommandRegistration(NamespacedId id, NamespacedId module)
{
    internal NamespacedId Id { get; } = id;

    internal NamespacedId Module { get; } = module;
}
