// SPDX-License-Identifier: AGPL-3.0-only

using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// A player who closes the game the moment it opens: the yard's own mesh is still being prepared then, and
/// the program ends cleanly all the same instead of preparing it on a graphics device that has gone.
/// </summary>
/// <remarks>Each run opens a GPU device, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
public class OpenedAndClosedAtOnceTests
{
    private const int Times = 12;

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    [Test]
    public void Dispose_RightAfterTheFirstFrame_EndsTheGameEveryTime()
    {
        for (var time = 0; time < Times; time++)
        {
            using var game = IdleGameRun.Open(
                new IdleGameArguments(
                    IdleGameArguments.FewestTicks, IdleGameArguments.DefaultSeed, Width: 64, Height: 64,
                    Report: null, _saves.Folder, AutosaveSeconds: 0, SaveSlot: null, LoadSlot: null,
                    AwayCapSeconds: 0, PlayerFolder: _saves.Player),
                IdleGameRun.BesideTheProgram);
            game.Frame();
        }
    }
}
