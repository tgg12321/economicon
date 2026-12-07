// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What a verb of <c>econ</c> leaves behind for the shell (design section 9).</summary>
internal static class ExitCode
{
    public const int Ok = 0;
    public const int ScenarioFailed = 1;
    public const int UsageError = 2;
    public const int EngineError = 3;
}
