// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools;

/// <summary>
/// Opens the recording <paramref name="named"/> for scrubbing: a game's own program finds it wherever it
/// keeps its recordings and opens it on the playback its host is running. The same shape as the console's own
/// call (<see cref="ConsoleRun"/>), because the panel hands a developer's typed line to a game the same way.
/// </summary>
/// <remarks>
/// A reason is written into <paramref name="answer"/> and its length returned <b>only</b> where the recording
/// could not be opened at all - no recording of that name, or a file this program cannot read. A recording
/// that was opened, or whose opening the program has only begun, answers nothing: the panel then shows the
/// name it asked for and where the playback stands, and a recording the playback itself refuses comes back as
/// a stop (<see cref="ScrubbedPlayback.Stopped"/>) and not as an answer here.
/// </remarks>
/// <param name="named">What was typed into the panel's own field, which is untrusted text.</param>
/// <param name="answer">
/// The buffer to write the reason into, <see cref="ToolsScreen.MostCharactersALineHolds"/> long.
/// </param>
/// <returns>How many characters of <paramref name="answer"/> were written, and 0 where it opened.</returns>
public delegate int RecordingToScrub(ReadOnlySpan<char> named, Span<char> answer);
