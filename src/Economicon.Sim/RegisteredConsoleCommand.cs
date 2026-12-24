// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One console command of a world as a host reads it back: what to ask for and what asking does. This is the
/// list a console or a tool shows whoever is looking for a command to use (the visibility rule: what can be
/// asked is learned without reading code).
/// </summary>
/// <param name="Id">The command's stable identity, <c>pack:name</c>.</param>
/// <param name="Means">What asking for it does, in the module's own one line.</param>
public readonly record struct RegisteredConsoleCommand(NamespacedId Id, string Means);
