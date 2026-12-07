// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What a finished child process left on each stream, and the code it exited with.</summary>
internal readonly record struct Printed(int ExitCode, string StandardOutput, string StandardError)
{
    /// <summary>
    /// How much of a stream a message about the child carries, so nothing another program prints makes an
    /// unbounded message (.claude/rules/visibility.md).
    /// </summary>
    private const int MostCharactersQuoted = 2_000;

    /// <summary>What the child printed on both streams, each labelled and each bounded.</summary>
    public string OnBothStreams =>
        $"standard output {Quoted(StandardOutput)} and on standard error {Quoted(StandardError)}";

    private static string Quoted(string printed) =>
        printed.Length <= MostCharactersQuoted
            ? $"'{printed}'"
            : $"'{printed[..MostCharactersQuoted]}' and {printed.Length - MostCharactersQuoted} characters more";
}
