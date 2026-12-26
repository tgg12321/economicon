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
/// <param name="ChangesTheWorld">
/// Whether running it changes the world rather than only reading it, which is what a console refuses a line
/// for over a run that takes no command of its own - a playback of a recording
/// (work/m5-replay-scrubber/plan.json, T6). False for everything a module registers: a console command runs
/// between two ticks and the world's store access check stops one that writes, so what changes a world is
/// always one of the engine's own methods, which submits a command.
/// </param>
public sealed record ConsoleEntry(
    string Name, IReadOnlyList<ConsoleArgument> Takes, string Means, bool ChangesTheWorld = false);
