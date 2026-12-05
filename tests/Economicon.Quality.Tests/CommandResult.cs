// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>What a finished program reported: its exit code and what it printed on each stream.</summary>
internal sealed record CommandResult(int ExitCode, string StandardOutput, string StandardError)
{
    /// <summary>Everything it printed: standard output, then standard error.</summary>
    public string Output => StandardOutput + StandardError;
}
