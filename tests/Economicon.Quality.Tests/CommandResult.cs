// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>What a finished program reported: its exit code and everything it printed.</summary>
internal sealed record CommandResult(int ExitCode, string Output);
