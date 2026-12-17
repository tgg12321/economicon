// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One run's world played inside a session, recorded as it goes into the two files of the run folder that
/// say what happened: the replay (<c>replay.erpl</c>, docs/formats/replay-file.md) and the command log
/// (<c>commands.ecmd</c>, docs/formats/command-log-file.md), which is the replay's own log written out
/// beside it. The session, the replay and both files end together. A run holds one of these and plays a
/// tick through it (<see cref="ScenarioRun"/>).
/// </summary>
internal sealed class PlayedWorld : IDisposable
{
    private readonly FileStream _logFile;
    private readonly FileStream _replayFile;
    private readonly ReplayWriter _replay;

    private PlayedWorld(FileStream logFile, FileStream replayFile, ReplayWriter replay, PlaySession session)
    {
        _logFile = logFile;
        _replayFile = replayFile;
        _replay = replay;
        Session = session;
    }

    /// <summary>
    /// The session the world is played inside: its player slots, its turn delay, the turn it last gathered
    /// and the tick it waits on, for a host that reports what the run is doing
    /// (.claude/rules/visibility.md).
    /// </summary>
    public PlaySession Session { get; }

    /// <summary>
    /// Opens the run's replay and command log in <paramref name="folder"/>, writes the replay's head from
    /// <paramref name="inputs"/> and <paramref name="modules"/>, and builds the session of
    /// <paramref name="slotCount"/> player slots over <paramref name="world"/>. The session records into
    /// the replay's own command log, whose bytes the log file is handed as they are written, so the commands
    /// of the two files cannot differ. The log's header names the command types the world's modules
    /// registered, so a record naming its type by key alone reads back as <c>pack:name</c> without the run's
    /// module list (.claude/rules/moddability.md). The head records <paramref name="content"/> beside the
    /// modules, so a playback of the replay is held to the packs the run read and to the defs they resolved
    /// to, not to its module list alone.
    /// </summary>
    /// <exception cref="IOException">The folder already holds a file of one of those two names.</exception>
    public static PlayedWorld Of(
        World world,
        RunFolder folder,
        int slotCount,
        ReplayWorldInputs inputs,
        IReadOnlyList<ReplayModule> modules,
        ContentFingerprint content)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(folder);

        var logFile = folder.CreateFile(RunFiles.Commands);
        FileStream? replayFile = null;
        try
        {
            replayFile = folder.CreateFile(RunFiles.Replay);
            var replay = new ReplayWriter(
                replayFile, inputs, modules, OnePlayerSession.CommandTypesOf(world), logFile,
                content: content);
            return new PlayedWorld(
                logFile,
                replayFile,
                replay,
                OnePlayerSession.Over(
                    world, replay.CommandLog, slotCount, inputs.CommandPayloadByteLimit));
        }
        catch
        {
            replayFile?.Dispose();
            logFile.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Plays one tick: the turn is gathered, put on the transport, polled back, applied through the world's
    /// command queue and recorded.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The turn had not arrived, which a peer that gathers its own turns cannot meet.
    /// </exception>
    public void PlayOneTick() => OnePlayerSession.PlayOneTick(Session);

    /// <summary>Records the state hash the world was at after <paramref name="tick"/> in the replay.</summary>
    public void Checkpoint(long tick, ulong hash) => _replay.Checkpoint(tick, hash);

    /// <summary>
    /// Puts what the replay and its command log are holding on their files, which the run does when it ends
    /// so that a reader that opens the report and then the files it names finds every command the report
    /// counts.
    /// </summary>
    public void FlushTheReplay() => _replay.Flush();

    // The replay before the streams it writes: the bytes it holds are in both files by then.
    public void Dispose()
    {
        _replay.Dispose();
        _replayFile.Dispose();
        _logFile.Dispose();
    }
}
