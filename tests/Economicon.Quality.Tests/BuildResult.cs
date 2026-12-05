// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>What a finished build reported: its exit code, its errors and everything it printed.</summary>
internal sealed record BuildResult(int ExitCode, IReadOnlyList<BuildError> Errors, string Output);
