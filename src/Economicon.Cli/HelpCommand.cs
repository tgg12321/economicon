// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ help</c>: every verb this binary has with its options and exit codes, and the file
/// formats it reads and writes with their format versions, and every form a state query takes, printed from
/// <see cref="Verbs.All"/> - the same table <see cref="Program"/> dispatches by. This is how an agent learns what the binary can do without
/// reading its code (.claude/rules/visibility.md).
/// </summary>
internal static class HelpCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        switch (options)
        {
            case []:
                SayItPlainly(output);
                return ExitCode.Ok;
            case ["--json"]:
                JsonAnswer.Write(
                    output,
                    JsonSerializer.Serialize(HelpReport.OfThisBinary(), EconJsonContext.Default.HelpReport));
                return ExitCode.Ok;
            default:
                error.WriteLine($"Usage: {Verbs.Help.Usage}. Got: econ help {string.Join(' ', options)}");
                return ExitCode.UsageError;
        }
    }

    private static void SayItPlainly(TextWriter output)
    {
        output.WriteLine($"econ: {EngineInfo.Name}, contract v{EngineInfo.ContractVersion}.");
        output.WriteLine($"Verbs: {Verbs.Names}.");
        foreach (var verb in Verbs.All)
        {
            output.WriteLine();
            output.WriteLine($"{verb.Usage}");
            output.WriteLine($"  {verb.Summary}");
            foreach (var option in verb.Options)
            {
                output.WriteLine($"  {option,-28} {option.Means}");
            }

            output.WriteLine($"  Exit codes: {string.Join("; ", verb.ExitCodes.Select(Said))}.");
        }

        output.WriteLine();
        var query = StateQueryForms.OfThisBinary();
        output.WriteLine($"State query forms, described in {query.Documented}:");
        foreach (var form in query.Forms)
        {
            output.WriteLine($"  {form}");
        }

        output.WriteLine();
        output.WriteLine("File formats:");
        foreach (var format in FileFormat.All)
        {
            output.WriteLine(FormattableString.Invariant(
                $"  {format.Name} (format {format.FormatVersion}), described in {format.Documented}"));
        }
    }

    private static string Said(VerbExit exit) => FormattableString.Invariant($"{exit.Code} {exit.Means}");
}
