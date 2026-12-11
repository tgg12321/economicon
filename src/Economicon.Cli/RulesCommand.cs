// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ rules samples</c>: what this build makes of the engine's generated sample rules. The
/// NativeAOT check runs it on both builds, so the rules are compiled and evaluated by the binary that
/// prints them.
/// </summary>
internal static class RulesCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        switch (options)
        {
            case ["samples"]:
                output.WriteLine(RuleSamplesReport.OfEverySample().AsText());
                return ExitCode.Ok;
            case ["samples", "--json"]:
                JsonAnswer.Write(
                    output,
                    JsonSerializer.Serialize(
                        RuleSamplesReport.OfEverySample(), EconJsonContext.Default.RuleSamplesReport));
                return ExitCode.Ok;
            default:
                error.WriteLine(
                    $"Usage: econ rules samples [--json]. Got: econ rules{string.Concat(options.Select(option => $" {option}"))}");
                return ExitCode.UsageError;
        }
    }
}
