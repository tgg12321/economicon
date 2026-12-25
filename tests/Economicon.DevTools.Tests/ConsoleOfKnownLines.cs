// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools.Tests;

/// <summary>
/// The console a game's program hands the tools, standing in for the one registry a run's lines go through:
/// it knows one line and refuses every other by name, and both answers are lines it already holds, so the
/// stand-in itself costs a frame nothing however many lines it runs.
/// </summary>
/// <remarks>
/// What the registry does with a line is <c>Economicon.Session</c>'s and is tested there; what these tests
/// are about is that the line the console widget was typed into reaches it and that its answer comes back out
/// of the tools' own tree.
/// </remarks>
internal sealed class ConsoleOfKnownLines
{
    /// <summary>The one line this console runs.</summary>
    internal const string TheLineItRuns = "wage";

    /// <summary>What that line is answered with.</summary>
    internal const string TheAnswerItGives = "wage is 5";

    /// <summary>A line naming an entry this run has none of.</summary>
    internal const string TheLineItRefuses = "wag";

    /// <summary>The reason every line but the one it runs is refused with.</summary>
    internal const string TheReasonItRefuses = "this run has nothing named by that line.";

    /// <summary>How many lines the console has been asked to run.</summary>
    internal int LinesRun { get; private set; }

    /// <summary>Runs one line, as the <see cref="ConsoleRun"/> a game's program hands in.</summary>
    internal int Run(ReadOnlySpan<char> line, Span<char> answer)
    {
        this.LinesRun++;
        var shown = line.SequenceEqual(TheLineItRuns) ? TheAnswerItGives : TheReasonItRefuses;
        shown.CopyTo(answer);
        return shown.Length;
    }
}
