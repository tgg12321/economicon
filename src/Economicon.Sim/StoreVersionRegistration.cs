// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One store's version as its module declared it (<see cref="ModuleBuilder.VersionStore"/>): the store, the
/// version its values are written at, and the module that declared it, which is the module a load error
/// about the version names.
/// </summary>
internal readonly struct StoreVersionRegistration(NamespacedId store, int version, NamespacedId module)
{
    internal NamespacedId Store { get; } = store;

    internal int Version { get; } = version;

    internal NamespacedId Module { get; } = module;
}
