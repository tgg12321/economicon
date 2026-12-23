// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleScene.Presentation;

/// <summary>
/// Whether the frames have everything the scene is drawn with, as a capture asks before it keeps a picture:
/// the figures' picture, the ground they stand on and the tick's text each arrive on their own, in the
/// background, so a frame drawn before they do is a frame short of them rather than a frame that waited.
/// </summary>
/// <param name="FigurePicture">The picture every figure is drawn with has reached the GPU.</param>
/// <param name="Ground">The ground's geometry has reached the GPU and its material resolves to a picture.</param>
/// <param name="TickText">The tick's glyphs are drawn, with none pending and no atlas page unsent.</param>
/// <param name="Failure">Why a resource will never arrive, or null while one is merely still coming.</param>
public readonly record struct SceneReadiness(bool FigurePicture, bool Ground, bool TickText, Exception? Failure)
{
    /// <summary>Every resource is drawn with, so the next frame is a picture of the whole scene.</summary>
    public bool Ready => this.FigurePicture && this.Ground && this.TickText;

    /// <summary>
    /// What is still missing, in words a run prints when it gives up waiting, with the reason a resource
    /// failed where there is one. Empty once the scene is <see cref="Ready"/>.
    /// </summary>
    public string Unfinished()
    {
        if (this.Ready)
        {
            return string.Empty;
        }

        var missing = new List<string>(3);
        if (!this.FigurePicture)
        {
            missing.Add("the figures' picture");
        }

        if (!this.Ground)
        {
            missing.Add("the ground they stand on");
        }

        if (!this.TickText)
        {
            missing.Add("the tick's text");
        }

        var named = string.Join(", ", missing);
        return this.Failure is { } failure ? $"{named} (failed: {failure.Message})" : named;
    }
}
