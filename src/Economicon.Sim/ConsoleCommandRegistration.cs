// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One console command as the world being built holds it: what a console and a control client are told about
/// it, and the module that registered it, which is the module a load error about the command names.
/// </summary>
internal readonly struct ConsoleCommandRegistration(ConsoleEntry entry, NamespacedId module)
{
    internal ConsoleEntry Entry { get; } = entry;

    internal NamespacedId Module { get; } = module;
}
