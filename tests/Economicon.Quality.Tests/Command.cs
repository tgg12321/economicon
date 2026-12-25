// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// Runs a program to its end and reports what it printed. When its time is up the program is stopped with
/// every process it started, so no test can hang on one or leave one behind.
/// </summary>
internal static class Command
{
    public static async Task<CommandResult> RunAsync(
        string workingDirectory, TimeSpan timeout, string program, params string[] arguments)
    {
        using var running = RunningCommand.Start(workingDirectory, program, arguments);
        return await running.WaitAsync(timeout);
    }

    /// <summary>As <see cref="RunAsync"/>, with one more environment variable set for the program.</summary>
    public static async Task<CommandResult> RunWithAsync(
        string workingDirectory, TimeSpan timeout, (string Name, string Value) environmentVariable,
        string program, params string[] arguments)
    {
        using var running = RunningCommand.Start(
            workingDirectory,
            program,
            arguments,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [environmentVariable.Name] = environmentVariable.Value,
            });
        return await running.WaitAsync(timeout);
    }
}
