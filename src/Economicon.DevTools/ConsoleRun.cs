// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools;

/// <summary>
/// Runs one line typed into the tools' console and answers the line to show for it: what the entry it named
/// came back with, or the reason it was refused. The game's program hands one in, because the registry a line
/// runs through belongs to a session and presentation never names a world or a session (design section 3).
/// </summary>
/// <param name="line">The line as it was typed, which the console neither trims nor completes.</param>
public delegate string ConsoleRun(string line);
