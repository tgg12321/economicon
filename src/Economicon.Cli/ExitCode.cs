// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What a verb of <c>econ</c> leaves behind for the shell (design section 9).</summary>
internal static class ExitCode
{
    public const int Ok = 0;
    public const int ScenarioFailed = 1;

    /// <summary>Content faults: the work's own failure, which is the same code as a failed scenario.</summary>
    public const int ContentFaults = 1;
    public const int UsageError = 2;
    public const int EngineError = 3;

    /// <summary>
    /// Nothing of the name asked for is loaded: a sound pack set may still hold no def of that name, so
    /// this is neither a fault of a pack nor a mistake in the command line.
    /// </summary>
    public const int NothingOfThatName = 4;
}
