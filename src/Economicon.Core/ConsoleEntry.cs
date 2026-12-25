// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One thing a console or a control client may run, as it is told about it: a method of the control API or a
/// console command a module registered. A declaration alone - what it is called, what it does and what it
/// takes - so the one list a console shows is the one list a client is given, whichever side holds the code
/// that runs it.
/// </summary>
/// <param name="Name">The name a request or a typed line carries.</param>
/// <param name="Takes">The arguments the request's params must hold, in the order they are printed in.</param>
/// <param name="Means">What running it does, in one line, and what it answers.</param>
public sealed record ConsoleEntry(string Name, IReadOnlyList<ConsoleArgument> Takes, string Means);
