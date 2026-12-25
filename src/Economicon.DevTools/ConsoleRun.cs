// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools;

/// <summary>
/// Runs one line typed into the tools' console and writes the line to show for it - what the entry it named
/// came back with, or the reason it was refused - into <paramref name="answer"/>, answering how many
/// characters it wrote. The game's program hands one in, because the registry a line runs through belongs to
/// a session and presentation never names a world or a session (design section 3).
/// </summary>
/// <remarks>
/// Characters, not strings, on both sides: the console runs a line every frame while an agent drives it and a
/// frame of this engine allocates nothing (work/m5-devtools-console/goal.md, <i>Performance</i>). The buffer
/// is the tools' own and holds <see cref="ToolsScreen.MostCharactersALineHolds"/> characters; whatever is
/// written past it is cut, as the console's own answers are.
/// </remarks>
/// <param name="line">The line as it was typed, which the console neither trims nor completes.</param>
/// <param name="answer">The buffer to write the line to show into.</param>
public delegate int ConsoleRun(ReadOnlySpan<char> line, Span<char> answer);
