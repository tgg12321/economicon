// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using Economicon.UI;
using Economicon.UI.Tests;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// The engine's own connection from a window's input to a screen of widgets (<see cref="ScreenInput"/>),
/// which is what a game hands its host as the interface step. Every other test here drives a screen through
/// it, so what it carries - the pointer, the focus, the typing, the wheel, a mod's own widget kind - is
/// tested where those answers are; these are the frames it must cost nothing, and the say the screen's owner
/// keeps over whether the screen is in front of the player at all.
/// </summary>
public partial class GameHostTests
{
    /// <summary>
    /// What the connection costs a running frame in managed memory while the pointer moves over the screen:
    /// nothing. The pointer is reported on every measured frame and the screen answers the widget under it.
    /// </summary>
    [Test]
    public void NextFrame_WithThePointerMovingOverAScreen_AllocatesNothing()
    {
        using var screen = AButtonTheWholeScreenWide();
        screen.Settle();

        Assert.That(Allocation.Measure(10, 64, screen.MoveThePointerOverAFrame), Is.Zero);
    }

    /// <summary>
    /// What the connection costs a running frame with nothing happening: nothing. An idle frame still asks
    /// the screen what it took, reports the pointer where it already is and resolves the bindings against
    /// the answer.
    /// </summary>
    [Test]
    public void NextFrame_WithNothingHappeningOverAScreen_AllocatesNothing()
    {
        using var screen = AButtonTheWholeScreenWide();
        screen.Settle();

        Assert.That(Allocation.Measure(10, 64, screen.IdleFrame), Is.Zero);
    }

    /// <summary>
    /// A screen its owner has taken out of the player's way is told nothing: the pointer never reaches the
    /// widget under it, so the button it was hovering goes back to its resting face.
    /// </summary>
    [Test]
    public void NextFrame_WhileTheScreenIsNotShowing_TellsItNothingOfThePointer()
    {
        using var screen = AButtonTheWholeScreenWide();
        screen.MoveTo(5, 5);
        screen.Settle();
        Assert.That(screen.ColourAt(1, 1), Is.EqualTo(NeutralLook.HoveredSurface), "the button under the pointer");

        screen.Input.Showing = false;
        screen.MoveTo(6, 6);
        screen.Settle();

        Assert.That(screen.ColourAt(1, 1), Is.EqualTo(NeutralLook.Surface), "the button at rest again");
    }

    /// <summary>
    /// The widget a key activated, which is what an owner that runs the command a widget is bound to needs
    /// of the keyboard exactly as it needs <see cref="ScreenInput.WidgetTheClickLandedOn"/> of the pointer:
    /// a player at the keyboard alone presses a button by giving it the focus and activating it, and an
    /// owner told only of clicks would leave that button doing nothing.
    /// </summary>
    [Test]
    public void NextFrame_ActivatingTheFocusedWidgetByKey_NamesTheWidgetTheKeyboardPressed()
    {
        using var screen = AButtonTheWholeScreenWide();
        screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        screen.PressTheKeyBoundTo(NavigationAction.Activate);

        Assert.That(screen.Input.WidgetTheKeyboardPressed, Is.EqualTo(screen.Widget));
    }

    /// <summary>
    /// And only in the frame it happened in: what the widget was bound to is run between frames, so a frame
    /// with no activation in it must leave an owner nothing to run again.
    /// </summary>
    [Test]
    public void NextFrame_AfterTheFrameAKeyActivatedAWidgetIn_NamesNoWidgetTheKeyboardPressed()
    {
        using var screen = AButtonTheWholeScreenWide();
        screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);
        screen.PressTheKeyBoundTo(NavigationAction.Activate);

        screen.IdleFrame(0);

        Assert.That(screen.Input.WidgetTheKeyboardPressed, Is.EqualTo(WidgetTree.NoWidget));
    }

    private static WidgetScreen AButtonTheWholeScreenWide() => new(static tree => tree.Add(
        WidgetTree.Root,
        tree.KindFor(WidgetTree.Button),
        new WidgetLayout { Width = WidgetScreen.Pixels, Height = 10 },
        new ButtonWidget("buy", new FixedAdvanceFontFace(), 2),
        id: "button"));
}
