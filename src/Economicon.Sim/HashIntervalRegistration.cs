// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One store's own hash interval as a module asked for it (<see cref="ModuleBuilder.HashEvery"/>): the store,
/// how many ticks apart its hash is taken, and the module that asked, which is the module a load error about
/// the interval names.
/// </summary>
internal readonly struct HashIntervalRegistration(NamespacedId store, int ticks, NamespacedId module)
{
    internal NamespacedId Store { get; } = store;

    internal int Ticks { get; } = ticks;

    internal NamespacedId Module { get; } = module;
}
