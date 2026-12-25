// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Platform;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// The screen a served world shows, as its control clients reach it. The methods themselves are the ones a
/// windowed host serves (<see cref="ScreenControl"/>), compiled in rather than written again, so a client
/// asking a serve and a client asking a window get the same answers in the same shapes
/// (work/m5-ui-control/goal.md, <i>Over the control API</i>).
/// </summary>
internal sealed partial class ServedWorld
{
    // The screen handed in with the world, or null where none was: a serve handed none leaves the UI methods
    // out of its table altogether, as it leaves out the screenshot it has no view for, so a client is told
    // the method is unknown rather than waiting on a screen that will never be served.
    private readonly DrivenScreen? _screen;

    // The frames the screen has been served at. A serve has no frame loop: a frame happens because a request
    // needs the screen to stand still, so these are the frames the clients themselves asked for.
    private long _framesAsked;

    /// <summary>
    /// What a client may ask the screen of this serve, or nothing where no screen was handed in. A request
    /// draws the frames it waits for itself (<see cref="ScreenControl"/>), which here is the layout alone:
    /// nothing of a renderer stands between a served world and the tree a client reads off it.
    /// </summary>
    private IReadOnlyList<(string Name, ControlMethod Method)> TheScreenMethods() =>
        _screen is not { } screen
            ? []
            : ScreenControl.MethodsFor(
                () => screen.Reads,
                screen.AtMilliseconds,
                () => screen.ServeAFrame(++_framesAsked),
                new DrivenClick(screen.Click));

    // The actions a button on the screen gives, each submitted from the one slot a serve answers for, so a
    // click lands in a tick exactly as world:submit-command's order does and the run's recording holds it.
    private ActionCommands TheCommandsAClickGives() =>
        new(
            (type, payload) => _ = _run.Submit(TheClientsSlot, type, payload),
            PlaySessionBuilder.DefaultMessageByteLimit);
}
