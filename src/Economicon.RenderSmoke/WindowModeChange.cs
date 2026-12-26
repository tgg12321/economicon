// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.RenderSmoke;

/// <summary>
/// One change of window mode as a player sees it: how long after asking the first picture at the new size was
/// finished, and whether that picture was the right one.
/// </summary>
/// <param name="Mode">The mode asked for, as the setting names it.</param>
/// <param name="Before">The picture's size in pixels before the change.</param>
/// <param name="First">The size of the first picture that differed from <paramref name="Before"/>.</param>
/// <param name="Settled">The size the pictures after it came to.</param>
/// <param name="Took">From asking for the mode to that first picture being finished.</param>
/// <param name="PictureRight">Whether every pixel of that first picture was the colour drawn.</param>
internal sealed record WindowModeChange(
    string Mode,
    (int Width, int Height) Before,
    (int Width, int Height) First,
    (int Width, int Height) Settled,
    TimeSpan Took,
    bool PictureRight)
{
    /// <summary>The picture is right within a second of asking (work/window-settings/goal.md, Performance).</summary>
    public static TimeSpan Limit => TimeSpan.FromSeconds(1);

    /// <summary>What was wrong with the change, or null where the picture was right in time.</summary>
    public string? Fault =>
        First == Before ? $"the picture is still {Of(Before)}, the size it had before {Mode}"
        : First != Settled ? $"the first picture in {Mode} was {Of(First)} and the size went on to {Of(Settled)}"
        : !PictureRight ? $"the first picture in {Mode} had wrong pixels"
        : Took > Limit ? $"{Mode} took {Milliseconds(Took)}, past the {Milliseconds(Limit)} the goal allows"
        : null;

    /// <summary>The change in one line, for whoever reads the run.</summary>
    public string Said =>
        $"{Mode} {Of(Before)} -> {Of(First)}, picture there after {Milliseconds(Took)} (limit {Milliseconds(Limit)})";

    private static string Of((int Width, int Height) size) =>
        string.Create(CultureInfo.InvariantCulture, $"{size.Width}x{size.Height}");

    private static string Milliseconds(TimeSpan time) =>
        string.Create(CultureInfo.InvariantCulture, $"{time.TotalMilliseconds:F1} ms");
}
