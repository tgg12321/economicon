// SPDX-License-Identifier: AGPL-3.0-only

namespace IdleGame.Rendering.Tests;

/// <summary>
/// A folder of save slots belonging to one test, made and removed with it. Every test that opens the game
/// names one: a run that named none would save into the player's own folder on the machine the test runs on,
/// which is the owner's PC (work/m7-idle-game/progress.md, the orchestrator's note).
/// </summary>
internal sealed class SavesOfItsOwn : IDisposable
{
    /// <summary>Where this test's slots live. Nothing is made until a save is written.</summary>
    public string Folder { get; } =
        Path.Combine(Path.GetTempPath(), $"economicon-idle-saves-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(this.Folder))
        {
            Directory.Delete(this.Folder, recursive: true);
        }
    }
}
