// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools;

/// <summary>
/// Submits one tunable's new value from the tools' panel and writes the line to show for it - that it was
/// taken, or the reason it was refused - into <paramref name="answer"/>, answering how many characters it
/// wrote. The change is submitted as a command, so a run replays to the same hash whether a tunable was
/// changed from the panel or from the console. The game's program hands one in, for the same reason it hands
/// in a <see cref="ConsoleRun"/>.
/// </summary>
/// <param name="tunable">The <c>pack:name</c> of the tunable, as the panel lists it.</param>
/// <param name="value">The value as it was typed, which the panel neither parses nor rounds.</param>
/// <param name="answer">
/// The buffer to write the line to show into, which holds
/// <see cref="ToolsScreen.MostCharactersALineHolds"/> characters.
/// </param>
public delegate int TunableChange(ReadOnlySpan<char> tunable, ReadOnlySpan<char> value, Span<char> answer);
