// SPDX-License-Identifier: AGPL-3.0-only

extern alias idlegame;

using idlegame::IdleGame.Run;

namespace Economicon.Cli;

/// <content>
/// Everything a pass composes before its first measured frame: the line the game is opened for, the save the
/// catch-up row carries on from, and the frames it takes until a frame has drawn the whole game.
/// </content>
internal sealed partial class IdleFrameLoad
{
    // The line a player's own shortcut comes to, with three things named rather than left to the machine the
    // pass runs on: the window's size, because the budget is stated at one size; the folders the slots and
    // the player's settings live in, because a run that named neither would write into the folders of
    // whoever plays on this PC (work/m7-idle-game/progress.md); and the save timer, which only the saving
    // row turns on. The window stays hidden, which is what every run of this game opens
    // (IdleGameArguments).
    private IdleGameArguments TheLine(bool savesItself) =>
        new(Ticks: 1,
            IdleGameArguments.DefaultSeed,
            _widthInPixels,
            _heightInPixels,
            Report: null,
            _saves,
            savesItself ? SavesItselfEverySeconds : 0,
            SaveSlot: null,
            LoadSlot: _away > TimeSpan.Zero ? Slot : null,
            AwayCapSeconds: TheCapThatCarriesTheWholeAbsenceOn(),
            Screen: _screen,
            Control: null,
            PlayerFolder: _player);

    // A cap at least as long as the absence the row carries on, so what is measured is the whole of it and
    // not the hour a line that named no cap would stop at (TimeAway.DefaultCapSeconds). Rounded up, because
    // a cap of fewer seconds than the absence would cut its last ticks off.
    private int TheCapThatCarriesTheWholeAbsenceOn() =>
        _away > TimeSpan.Zero ? (int)Math.Ceiling(_away.TotalSeconds) : 0;

    // A game of the same packs, played a little, saved into the row's own slot, and its file put back in time
    // by the absence the row carries on: the run reads that file's last-write time and the wall clock, and
    // neither is a scene's to fake (CarryingOnFromASaveTests does the same). The game is closed again before
    // the measured one opens, because SDL allows one app in a process at a time.
    private void SaveAGameAndPutItDownFor(TimeSpan away)
    {
        using (var earlier = IdleGameRun.Open(TheLineThatWritesTheSave(), _root))
        {
            while (!earlier.HasPlayed(TicksBeforeTheSave))
            {
                earlier.Frame();
            }

            var written = earlier.SavesWritten;
            earlier.AskForASave(Slot);
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (earlier.SavesWritten == written && waited.Elapsed < LongestSave)
            {
                earlier.Frame();
            }

            earlier.WaitForTheSavesAskedFor();
            if (earlier.SavesWritten == written)
            {
                throw new InvalidOperationException(
                    $"The catch-up row's save was never written in {LongestSave}, so there is no game to "
                        + "carry on.");
            }
        }

        File.SetLastWriteTimeUtc(new SaveSlots(_saves).FileOf(Slot), DateTime.UtcNow - away);
    }

    // The line the game that writes the save is opened for: the same packs and folders, a window of one
    // pixel because nothing of it is measured, and the game's own timer off so the only save written is the
    // one asked for here.
    private IdleGameArguments TheLineThatWritesTheSave() =>
        new(TicksBeforeTheSave,
            IdleGameArguments.DefaultSeed,
            Width: _widthInPixels,
            Height: _heightInPixels,
            Report: null,
            _saves,
            AutosaveSeconds: 0,
            SaveSlot: null,
            LoadSlot: null,
            AwayCapSeconds: 0,
            Screen: _screen,
            Control: null,
            PlayerFolder: _player);

    // Every workshop published and drawn on its own patch of yard, the picture and the yard's geometry
    // arrived and every glyph the screen's words asked for rasterized and carried to the GPU, before the
    // first frame a caller runs (IdleGameRun.HasPlayed). A warm-up counted in frames alone is not enough:
    // whether the frame that asks for the picture falls inside a measurement would depend on how fast the PC
    // drew the frames before it (work/m7-idle-game/progress.md, T4).
    private void WarmUpUntilAFrameHasDrawnTheWholeGame()
    {
        for (var frame = 0; !_game.HasPlayed(FirstTick); frame++)
        {
            if (frame >= MostWarmUpFrames)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant($"The idle game drew no whole frame of itself in ")
                        + FormattableString.Invariant($"{MostWarmUpFrames} frames: tick {_game.Tick}, ")
                        + FormattableString.Invariant($"{_game.Frames} frames, screen {_game.Screens.Screen}."));
            }

            _ = _game.Frame();
        }

        // The warm-up's own frames are not the row's: a row reports the frames it measured.
        _framesRun = 0;
    }
}
