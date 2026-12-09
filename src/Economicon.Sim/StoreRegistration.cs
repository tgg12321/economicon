// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One store as the world being built holds it: the store itself and the module that registered it, which is
/// the module a load error about the store names.
/// </summary>
internal readonly struct StoreRegistration(IStateStore store, NamespacedId module)
{
    internal IStateStore Store { get; } = store;

    internal NamespacedId Module { get; } = module;
}
