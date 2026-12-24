// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools;

/// <summary>
/// Submits one tunable's new value from the tools' panel and answers the line to show for it: that it was
/// taken, or the reason it was refused. The change is submitted as a command, so a run replays to the same
/// hash whether a tunable was changed from the panel or from the console. The game's program hands one in,
/// for the same reason it hands in a <see cref="ConsoleRun"/>.
/// </summary>
/// <param name="tunable">The <c>pack:name</c> of the tunable, as the panel lists it.</param>
/// <param name="value">The value as it was typed, which the panel neither parses nor rounds.</param>
public delegate string TunableChange(string tunable, string value);
