// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The screen a served world shows, as the serve drives it: a serve has no window and no frame loop, so the
/// frames this screen is laid out and served at are the ones a client's own request asked for, and nothing
/// of a graphics library is reached to produce one. The screen itself is the caller's, built in
/// <see cref="OpenScreen"/>, and these are the four things the control methods over it need.
/// </summary>
/// <param name="Reads">
/// What a client reads the screen through and drives it by, which the screen serves at each frame.
/// </param>
/// <param name="ServeAFrame">
/// Lays the screen out and serves it at the frame number given, which is the point of a frame where the
/// screen stands still (<see cref="ScreenReads.ServeTheFrame"/>). The serve numbers the frames it asks for.
/// </param>
/// <param name="AtMilliseconds">
/// When the frame being served is, on the clock the screen's own frames are timed by, so an injected click
/// does not leave the hover resting since a time no frame reported.
/// </param>
/// <param name="Click">
/// Clicks one widget by ID and gives whatever command the widget the click landed on was bound to, which is
/// the game's own step with the widget reporting the pointer answered. The other four inputs are the
/// screen's answer alone, so the serve makes them itself.
/// </param>
public sealed record DrivenScreen(
    ScreenReads Reads,
    Action<long> ServeAFrame,
    Func<long> AtMilliseconds,
    Func<WidgetTree, string, long, InputRefusal> Click);
