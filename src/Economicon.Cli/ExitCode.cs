// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What a verb of <c>econ</c> leaves behind for the shell (design section 9).</summary>
internal static class ExitCode
{
    public const int Ok = 0;
    public const int ScenarioFailed = 1;

    /// <summary>Content faults: the work's own failure, which is the same code as a failed scenario.</summary>
    public const int ContentFaults = 1;

    /// <summary>
    /// The snapshot holds nothing the query names: the command line is a command line and the file is a
    /// snapshot, so neither is wrong; that world simply had no store, row, field, entity or series of that
    /// name. The same code as a scenario that failed, because it is the asking's own answer and not an error.
    /// </summary>
    public const int NothingInTheSnapshot = 1;

    /// <summary>
    /// A diff of two snapshots listed at least one difference: both files are snapshots and the command
    /// line is a command line, so nothing went wrong; the two states are simply not the same. The same
    /// code as a failed scenario, so a script that compares a run against a recorded one reads the answer
    /// off the exit code alone.
    /// </summary>
    public const int DifferencesFound = 1;
    public const int UsageError = 2;
    public const int EngineError = 3;

    /// <summary>
    /// A replay was refused because the playback loaded other content than the run recorded: a pack it has
    /// not, a pack at another version, or defs that resolved to another hash. The engine's own code and not
    /// a usage error, because the command line named the packs it was given and nothing in it was wrong;
    /// what cannot be done is the playback itself (design section 9). A refusal on the module list or the
    /// engine version stays a usage error: there the catalog the binary was built with is the answer.
    /// </summary>
    public const int ReplayOverOtherContent = 3;

    /// <summary>
    /// A save was refused because its state refers to content the packs loaded here have not. The same
    /// code and the same reason as a replay over other content: the command line named the packs it was
    /// given and nothing in it was wrong; what cannot be done is the load itself (design section 9). A save
    /// whose bytes are not a save, or which was made of another world's stores, stays a usage error: there
    /// the file the command line named is the answer.
    /// </summary>
    public const int SaveContentMissing = 3;

    /// <summary>
    /// Nothing of the name asked for is loaded: a sound pack set may still hold no def of that name, so
    /// this is neither a fault of a pack nor a mistake in the command line.
    /// </summary>
    public const int NothingOfThatName = 4;
}
