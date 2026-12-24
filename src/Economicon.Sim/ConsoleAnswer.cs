// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// What a console command answers: a line for whoever asked, and whether the command refused to carry out
/// what it was asked. A refusal is the module's own words for an argument it will not take, not a fault: the
/// world is untouched either way, and the host prints the reason to the caller that sent it.
/// </summary>
/// <param name="Text">What the command says, or the reason it refused.</param>
/// <param name="Refused">Whether <see cref="Text"/> is a refusal rather than an answer.</param>
public readonly record struct ConsoleAnswer(string Text, bool Refused)
{
    /// <summary>The command's answer to what it was asked.</summary>
    public static ConsoleAnswer Says(string text) => new(text, Refused: false);

    /// <summary>
    /// The command's refusal of what it was asked, saying what was wrong with it (the moddability rule: a
    /// bad input is refused loudly, with what was wrong).
    /// </summary>
    public static ConsoleAnswer Refuses(string reason) => new(reason, Refused: true);
}
