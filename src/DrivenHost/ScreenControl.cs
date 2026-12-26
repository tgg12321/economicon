// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a game host showing a
// screen: the host check includes this folder (its .csproj links it), so there is one copy of the logic and
// no assembly between them. An engine library cannot hold it - the control serve lives in
// Economicon.Session, which no presentation project reaches (PresentationArchitectureTests) - so the programs
// that compose both are where it lives, as the rest of this folder does
// (src/DrivenHost/DrivenTicks.cs says why).

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.DrivenHost;

/// <summary>
/// The screen of a hosted run as its control client reaches it: the tree read as JSON, a click, a focus
/// move, typed text, a scroll or a sort asked for by widget ID, and the keyboard's own navigating and
/// editing actions fired where the focus stands. Every method here is answered by the screen
/// the frame thread serves (<see cref="ScreenReads"/>), so an input goes through hit testing and the focus
/// exactly as a real mouse or keyboard leaves it, and a read is of one frame and never of half of two.
/// </summary>
internal static class ScreenControl
{
    /// <summary>Reads the screen the run is showing as one page of its widget tree.</summary>
    public const string Tree = "ui:tree";

    /// <summary>Clicks one widget by ID.</summary>
    public const string Click = "ui:click";

    /// <summary>Gives the keyboard to one widget by ID.</summary>
    public const string Focus = "ui:focus";

    /// <summary>Fires one navigation action, which is what a key of the keyboard does to a screen.</summary>
    public const string Navigate = "ui:navigate";

    /// <summary>Fires one editing action, which is what a key does to the text a field holds.</summary>
    public const string Edit = "ui:edit";

    /// <summary>Types text into one widget by ID.</summary>
    public const string Type = "ui:type";

    /// <summary>Turns the wheel over one widget by ID.</summary>
    public const string Scroll = "ui:scroll";

    /// <summary>Sorts one widget by one of its columns.</summary>
    public const string Sort = "ui:sort";

    // How long a request is given while the host draws frames for it. A read is served by the very next
    // frame, so a wait this long means the host has stopped drawing and no frame is coming; the client is
    // told rather than held for ever. The same five seconds DrivenTicks waits for a tick.
    private const int PatienceSeconds = 5;

    /// <summary>
    /// What a client may ask the screen of a hosted run to do. The names are ones <c>econ call</c> already
    /// knows, so the shipped client reaches a game host's screen without a list of its own.
    /// </summary>
    /// <param name="openScreen">
    /// The reads of the screen the host has open, or null where it has none: a host showing no screen refuses
    /// every method here by name rather than waiting for a frame that would never serve one.
    /// </param>
    /// <param name="atMilliseconds">
    /// When the frame an input is applied at is, on the clock the screen's frames are timed by, so an
    /// injected click does not leave the hover resting since a time no frame reported.
    /// </param>
    /// <param name="drawAFrame">
    /// Draws one frame of the run. A request runs on the thread that draws, and the screen is copied at a
    /// point of a later frame, so the frames an answer waits for are drawn from inside the request itself.
    /// </param>
    /// <param name="clickTheWidget">
    /// How the host's own screen answers a click by ID. Clicking is the one input a game does something more
    /// with: the widget the click landed on gives whatever command it was bound to, which is the game's own
    /// step with what reporting the pointer answered and no business of this wiring's. The other four inputs
    /// are the screen's answer and nothing else, so they are made here.
    /// </param>
    public static IReadOnlyList<(string Name, ControlMethod Method)> MethodsFor(
        Func<ScreenReads?> openScreen,
        Func<long> atMilliseconds,
        Action drawAFrame,
        DrivenClick clickTheWidget)
    {
        ArgumentNullException.ThrowIfNull(openScreen);
        ArgumentNullException.ThrowIfNull(atMilliseconds);
        ArgumentNullException.ThrowIfNull(drawAFrame);
        ArgumentNullException.ThrowIfNull(clickTheWidget);

        return
        [
            (Tree, Reading(openScreen, drawAFrame)),
            (Click, Driving(openScreen, drawAFrame, Click, (asked, screen, at) =>
                clickTheWidget(screen, asked.Widget, at))),
            (Focus, Driving(openScreen, drawAFrame, Focus, static (asked, screen, _) =>
                screen.Focus(asked.Widget))),
            (Navigate, Navigating(openScreen, drawAFrame)),
            (Edit, Editing(openScreen, drawAFrame)),
            (Type, Driving(openScreen, drawAFrame, Type, static (asked, screen, _) =>
                screen.TypeInto(asked.Widget, asked.Text))),
            (Scroll, Driving(openScreen, drawAFrame, Scroll, static (asked, screen, at) =>
                screen.ScrollBy(asked.Widget, asked.Notches, at))),
            (Sort, Driving(openScreen, drawAFrame, Sort, static (asked, screen, at) =>
                screen.SortBy(asked.Widget, asked.Column, at))),
        ];

        ControlMethod Driving(
            Func<ScreenReads?> open,
            Action draw,
            string name,
            Func<ScreenArguments, WidgetTree, long, InputRefusal> drive) =>
            (in ControlRequest request, Utf8JsonWriter result) =>
            {
                var asked = ScreenArguments.Of(request, name);
                var reads = ScreenThatIsOpen(open, name);
                var at = atMilliseconds();
                var answer = OffTheFrameThread(() => reads.Drive(screen => drive(asked, screen, at)), draw, name);

                // The widget is answered back because a refusal says which reason it was and not which
                // widget: an agent driving a screen reads the pair out of one line of its own log.
                result.WriteStartObject();
                result.WriteString("widget", asked.Widget);
                result.WriteString("refusal", NameOf(answer.Refusal));
                result.WriteNumber("frame", answer.Frame);
                result.WriteEndObject();
            };
    }

    // A navigation action is the one input that names no widget: the keyboard goes wherever the focus is, so
    // what a client asks for is the action and what it is told is which widget answered. An answer of its own
    // shape and not Driving's, because nothing was refused by name: an action nothing answered still reached
    // the screen, and the screen simply had nothing to do with it.
    private static ControlMethod Navigating(Func<ScreenReads?> openScreen, Action drawAFrame) =>
        Firing(openScreen, drawAFrame, Navigate, static (asked, screen) => screen.Navigate(asked.Action));

    // An editing action goes where the keyboard is for the same reason, and is answered the same way: what a
    // key bound to Backspace, select all or the clipboard does to the text a field holds is the field's own
    // answer, and an agent with no keyboard reaches it only here (progress.md, T10). The clipboard it copies
    // and pastes through is the control API's own and never the PC's: an agent driving a screen must not
    // take over what the person at the keyboard has on theirs.
    private static ControlMethod Editing(Func<ScreenReads?> openScreen, Action drawAFrame)
    {
        var clipboard = new InMemoryClipboard();
        return Firing(openScreen, drawAFrame, Edit, (asked, screen) => screen.Edit(asked.Editing, clipboard));
    }

    // One action fired at whatever holds the keyboard, and the widget that answered it, which is the shape
    // both actions of the keyboard are asked for and answered in.
    private static ControlMethod Firing(
        Func<ScreenReads?> openScreen,
        Action drawAFrame,
        string name,
        Func<ScreenArguments, WidgetTree, int> fire) =>
        (in ControlRequest request, Utf8JsonWriter result) =>
        {
            var asked = ScreenArguments.Of(request, name);
            var reads = ScreenThatIsOpen(openScreen, name);
            string? answeredBy = null;
            var answer = OffTheFrameThread(
                () => reads.Drive(screen =>
                {
                    var answered = fire(asked, screen);

                    // Read on the frame thread, where the screen stands still: the widget that answered is an
                    // index into that frame's tree and means nothing once the next frame has run.
                    answeredBy = answered == WidgetTree.NoWidget ? null : screen.IdOf(answered);
                    return InputRefusal.None;
                }),
                drawAFrame,
                name);

            result.WriteStartObject();
            result.WriteString("action", asked.NamedAction);
            if (answeredBy is { } widget)
            {
                result.WriteString("widget", widget);
            }
            else
            {
                result.WriteNull("widget");
            }

            result.WriteNumber("frame", answer.Frame);
            result.WriteEndObject();
        };

    /// <summary>
    /// What a refusal is called in an answer: the reason's own name with its first letter lowered, as every
    /// other field of this API is spelled. Read off the name rather than listed here, so a reason added to
    /// <see cref="InputRefusal"/> is answered by its name and never as a number nothing documents.
    /// </summary>
    public static string NameOf(InputRefusal refusal)
    {
        var reason = refusal.ToString();
        return string.Create(
            reason.Length,
            reason,
            static (written, name) =>
            {
                name.CopyTo(written);
                written[0] = char.ToLowerInvariant(written[0]);
            });
    }

    // The tree, written off the frame thread into a buffer of its own and copied into the client's writer
    // here: copying the bytes over is the whole of what the frame pays for a read
    // (work/m5-ui-control/progress.md, T6).
    private static ControlMethod Reading(Func<ScreenReads?> openScreen, Action drawAFrame)
    {
        var written = new MemoryStream();
        return (in ControlRequest request, Utf8JsonWriter result) =>
        {
            var asked = ScreenArguments.Of(request, Tree);
            var reads = ScreenThatIsOpen(openScreen, Tree);
            written.SetLength(0);
            _ = OffTheFrameThread(
                () => reads.Read(written, asked.From, asked.Limit, asked.FromRow, asked.RowLimit),
                drawAFrame,
                Tree);
            result.WriteRawValue(written.GetBuffer().AsSpan(0, (int)written.Length), skipInputValidation: true);
        };
    }

    private static ScreenReads ScreenThatIsOpen(Func<ScreenReads?> openScreen, string name) =>
        openScreen()
        ?? throw new InvalidOperationException(
            $"This run has no screen open, so '{name}' has no tree to answer from.");

    // The answer is written, and the input applied, on a thread of its own while the host goes on drawing.
    // The frame point is where the screen stands still, so a request answered on the thread that draws would
    // wait for a frame that cannot come until it returns - which is the deadlock this exists to avoid, and
    // the same shape as a screenshot's wait (DrivenTicks.WaitForTheFile).
    private static T OffTheFrameThread<T>(Func<T> answer, Action drawAFrame, string name)
    {
        var answering = Task.Run(answer);
        var waited = Stopwatch.StartNew();
        while (!answering.IsCompleted)
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(PatienceSeconds))
            {
                throw new InvalidOperationException(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "The run drew frames for {0} seconds and its screen served none of them, so '{1}' "
                        + "was not answered.",
                        PatienceSeconds,
                        name));
            }

            drawAFrame();
        }

        return answering.GetAwaiter().GetResult();
    }
}
