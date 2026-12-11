// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One run's world played inside a session, with every command of every turn recorded on a file of the run
/// folder (<c>commands.ecmd</c>, docs/formats/command-log-file.md): the session, its command log and the
/// file the log writes, which end together. A run holds one of these and plays a tick through it
/// (<see cref="ScenarioRun"/>).
/// </summary>
internal sealed class PlayedWorld : IDisposable
{
    private readonly FileStream _file;
    private readonly CommandLogWriter _log;

    private PlayedWorld(FileStream file, CommandLogWriter log, PlaySession session)
    {
        _file = file;
        _log = log;
        Session = session;
    }

    /// <summary>
    /// The session the world is played inside: its player slots, its turn delay, the turn it last gathered
    /// and the tick it waits on, for a host that reports what the run is doing
    /// (.claude/rules/visibility.md).
    /// </summary>
    public PlaySession Session { get; }

    /// <summary>
    /// Opens the run's command log in <paramref name="folder"/> and builds the session of
    /// <paramref name="slotCount"/> player slots over <paramref name="world"/>. The log's header names the
    /// command types the world's modules registered,
    /// so a record naming its type by key alone reads back as <c>pack:name</c> without the run's module list
    /// (.claude/rules/moddability.md).
    /// </summary>
    /// <exception cref="IOException">The folder already holds a file of the command log's name.</exception>
    public static PlayedWorld Of(World world, RunFolder folder, int slotCount)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(folder);

        var file = folder.CreateFile(RunFiles.Commands);
        try
        {
            var log = new CommandLogWriter(
                file,
                OnePlayerSession.CommandTypesOf(world),
                PlaySessionBuilder.DefaultCommandPayloadByteLimit,
                CommandLogWriter.DefaultBufferByteCapacity);
            return new PlayedWorld(file, log, OnePlayerSession.Over(world, log, slotCount));
        }
        catch
        {
            file.Dispose();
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

    /// <summary>
    /// Puts what the command log is holding on its file, which the run does when it ends so that a reader
    /// that opens the report and then the log it names finds every command the report counts.
    /// </summary>
    public void FlushTheLog() => _log.Flush();

    // The log before the stream it writes: the bytes it holds are in the file by then.
    public void Dispose()
    {
        _log.Dispose();
        _file.Dispose();
    }
}
