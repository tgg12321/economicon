// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.DrivenHost;
using Economicon.Session;
using IdleGame.Presentation;

namespace IdleGame.Run;

/// <summary>
/// A run of the game that hands its frames to a control client: started with <c>--control</c>, found through
/// the connection file it leaves in its run folder, and played by widget ID from there
/// (work/m7-idle-game/goal.md, <i>Agents can play it</i>). Every request runs on the thread that draws,
/// between two of its frames, so nothing reads live simulation state and no second loop advances the world.
/// </summary>
internal static class ControlledPlay
{
    // How long the run is given to acknowledge the speed its own simulation was started at. The world's
    // thread answers between two of its ticks, so a wait this long means the simulation never started.
    private const int PatienceSeconds = 30;

    /// <summary>
    /// Serves <paramref name="runFolder"/> until a client stops the run or the window is closed, and answers
    /// what the run played. The ticks the line asked for bound nothing here: what a served run plays is the
    /// client's to drive.
    /// </summary>
    /// <param name="game">The run being served, whose frames this draws.</param>
    /// <param name="runFolder">The folder to serve from, whose name is the run ID.</param>
    /// <param name="error">Where the serve writes what went wrong with a client.</param>
    /// <exception cref="InvalidOperationException">
    /// The folder could not be served, or a client's request failed the serve itself.
    /// </exception>
    public static IdleGameReport Serve(IdleGameRun game, string runFolder, TextWriter error)
    {
        // The clock the screen's frames are timed by, which is what a hover rests against: a driven click
        // lands at the millisecond the serve has been open for, so the pointer never rests at a time no frame
        // reported. The run's own wall clock is the saving's and is read nowhere near the simulation.
        var since = Stopwatch.StartNew();
        var ticks = new DrivenTicks(game.Host, IdleGameRun.Background, drawsTheFrame: game.Frame);

        // Before a client can reach the serve: every control a program queues leaves an acknowledgement for
        // whoever asked to retire, and the run queued the speed its game plays at when its simulation
        // started (IdleGameRun.StartTheSimulation). Without this a client's first pause would retire that
        // one instead of its own and be told the run stands at a tick it passed long ago, and every pause
        // after it would be one behind.
        RetireTheSpeedTheRunQueued(game, ticks);
        using var control = HostControl.AskedFor(
            runFolder, folder => MethodsOf(game, ticks, since, folder), error)
            ?? throw new InvalidOperationException($"The game could not serve control from '{runFolder}'.");
        while (!game.StopRequested && control.Failed is null)
        {
            // Through the driven ticks and not the run's loop: a client is told how many frames the run has
            // drawn, and a loop drawing behind its back would leave its own out of that count. The frame it
            // draws is the game's own, which asks for a save, carries the time it was away on, wakes its
            // loading thread and counts what it drew.
            _ = ticks.Draw(IdleGameRun.Background);
            control.RunWhatArrived();

            // Between requests, where no client is waiting for an acknowledgement of its own: a catch-up
            // queues the speed twice as it pauses the schedule and starts it again, with no client behind
            // either, and those are the run's to retire for the same reason as the one above.
            while (game.Host.TryReadSpeed(out _, out _))
            {
            }
        }

        if (control.Failed is { } failure)
        {
            throw new InvalidOperationException(failure);
        }

        // Before the report, so a run stopped while a save was in flight does not report fewer saves than it
        // wrote. Nothing is asked for after this.
        game.WaitForTheSavesAskedFor();
        return game.Report();
    }

    // Draws frames until the run's own queued speed has been acknowledged, which is the acknowledgement a
    // client must not be given.
    private static void RetireTheSpeedTheRunQueued(IdleGameRun game, DrivenTicks ticks)
    {
        var waited = Stopwatch.StartNew();
        while (!game.Host.TryReadSpeed(out _, out _))
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(PatienceSeconds))
            {
                throw new InvalidOperationException(
                    $"The game never acknowledged the speed its simulation was started at, in {PatienceSeconds} seconds.");
            }

            _ = ticks.Draw(IdleGameRun.Background);
        }
    }

    // What a client of a served run may ask it: the ticks, pictures and stop of the run, and the screen it
    // is showing read and driven by widget ID. Every name here is one the shipped client already knows, and
    // the game adds none of its own: `econ call` holds a closed list of method names, so a method named for
    // this game would be one no agent could reach (work/m7-idle-game/questions.md, A10). What the run played,
    // saved and showed is in the report it prints and in `--report`.
    private static IReadOnlyList<(string Name, ControlMethod Method)> MethodsOf(
        IdleGameRun game, DrivenTicks ticks, Stopwatch since, string runFolder) =>
        [
            .. HostControl.MethodsFor(ticks, game.RequestStop, runFolder),
            .. ScreenControl.MethodsFor(
                () => game.Screens.Reads,
                () => (long)since.Elapsed.TotalMilliseconds,
                () => ticks.Draw(IdleGameRun.Background),
                (_, id, at) => game.Screens.ReportAClickOn(id, at)),
        ];
}
