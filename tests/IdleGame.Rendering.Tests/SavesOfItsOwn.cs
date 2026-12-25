// SPDX-License-Identifier: AGPL-3.0-only

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The folders one test's own game writes into, made and removed with it: its save slots and the player
/// folder its settings live in. Every test that opens the game names both: a run that named neither would
/// write into the folders of whoever plays on the machine the test runs on, which is the owner's PC
/// (work/m7-idle-game/progress.md, the orchestrator's note).
/// </summary>
internal sealed class SavesOfItsOwn : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), $"economicon-idle-{Guid.NewGuid():N}");

    /// <summary>Where this test's slots live. Nothing is made until a save is written.</summary>
    public string Folder => Path.Combine(_root, "saves");

    /// <summary>Where this test's player settings live. Nothing is made until a setting is changed.</summary>
    public string Player => Path.Combine(_root, "player");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
