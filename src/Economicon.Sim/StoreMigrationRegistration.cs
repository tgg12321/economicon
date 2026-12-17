// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One step of one store's migration chain as its module registered it
/// (<see cref="ModuleBuilder.MigrateStore"/>): the store, the version the step reads, what it does, and the
/// module that registered it, which is the module a load error about the step names.
/// </summary>
internal readonly struct StoreMigrationRegistration(
    NamespacedId store, int fromVersion, StoreMigration migration, NamespacedId module)
{
    internal NamespacedId Store { get; } = store;

    internal int FromVersion { get; } = fromVersion;

    internal StoreMigration Migration { get; } = migration;

    internal NamespacedId Module { get; } = module;
}
