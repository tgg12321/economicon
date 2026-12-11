// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// One verb of <c>econ</c>: its name, what it does, what it takes, the exit codes it can leave behind, and
/// the code that runs it. <see cref="Verbs.All"/> holds one of these per verb and is both the table
/// <see cref="Program"/> dispatches by and the list <c>econ help</c> prints, so a verb the binary runs and a
/// verb help names cannot come apart (progress.md, T4).
/// </summary>
/// <param name="Name">The word that selects it on the command line.</param>
/// <param name="Summary">What it does, in one line, written for whoever is deciding whether to call it.</param>
/// <param name="Takes">What comes after its name before any option, or null where nothing does.</param>
/// <param name="Options">Every option it takes, in the order its usage line writes them.</param>
/// <param name="ExitCodes">Every code it can leave behind, lowest first.</param>
/// <param name="Run">
/// Runs it on the words after its name. Not part of what help prints: the table is description and dispatch
/// at once, and only the description is an answer.
/// </param>
internal sealed record CommandVerb(
    string Name,
    string Summary,
    string? Takes,
    IReadOnlyList<VerbOption> Options,
    IReadOnlyList<VerbExit> ExitCodes,
    [property: JsonIgnore] Func<string[], VerbHost, int> Run)
{
    /// <summary>
    /// The verb's usage line, built from what it takes and the options it has: what a verb prints when it is
    /// given something it does not know, and what help prints beside its summary.
    /// </summary>
    public string Usage =>
        $"econ {Name}{(Takes is null ? "" : $" {Takes}")}{string.Concat(Options.Select(option => $" [{option}]"))}";
}
