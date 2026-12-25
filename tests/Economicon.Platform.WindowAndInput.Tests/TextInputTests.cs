// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class TextInputTests
{
    private const string Title = "Economicon text input test";
    private const int Width = 320;
    private const int Height = 180;

    private const int WarmUpFrames = 8;
    private const int MeasuredFrames = 64;

    // The arena's own two limits, which nothing public reports: these tests press past them on purpose.
    private const int TextSlots = 32;
    private const int MoreCharsThanASlotHolds = 512;

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndInjection()
    {
        _app = new App(createGpuDevice: false);
        _window = new Window(_app, Title, Width, Height);
        _pump = new EventPump(_app);
        _injected = new InjectedInput(_window);
    }

    [OneTimeTearDown]
    public void DisposeTheWindowAndTheApp()
    {
        _window.Dispose();
        _app.Dispose();
    }

    // Every test starts with text input on and with nothing another test injected still waiting.
    [SetUp]
    public void StartTextInputAndDrainWhateverIsWaiting()
    {
        _window.StartTextInput();
        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void TextInputStarted_AfterStopTextInput_IsFalse()
    {
        _window.StopTextInput();

        Assert.That(_window.TextInputStarted, Is.False);
    }

    [Test]
    public void TextInputStarted_AfterStartTextInput_IsTrue()
    {
        Assert.That(_window.TextInputStarted, Is.True);
    }

    [Test]
    public void TypeText_UntilThePumpRuns_IsInNoInputState()
    {
        _injected.TypeText("a");

        Assert.That(_pump.Input.EventCount, Is.Zero);
    }

    [Test]
    public void TypeText_InTheFirstFrameAfterIt_ReadsBackAsTypedText()
    {
        _injected.TypeText("a");

        _pump.NextFrame();

        var typed = _pump.Input.EventAt(0);
        var kind = typed.Kind;
        var text = typed.Text.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.EventCount, Is.EqualTo(1));
            Assert.That(kind, Is.EqualTo(InputEventKind.TypedText));
            Assert.That(text, Is.EqualTo("a"));
        });
    }

    // The pool the text lands in belongs to the frame, so a later frame does not still carry it.
    [Test]
    public void EventCount_InTheFrameAfterTheText_IsZeroAgain()
    {
        _injected.TypeText("a");
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.That(_pump.Input.EventCount, Is.Zero);
    }

    // SDL turns the two events on per window and generates neither by default, so a host that has not asked
    // for text should not be handed any; injection goes round that gate, so the pump applies it itself.
    [Test]
    public void TypeText_WhileTextInputIsStopped_ReachesNoInputState()
    {
        _window.StopTextInput();

        _injected.TypeText("a");
        _pump.NextFrame();

        _window.StartTextInput();
        Assert.That(_pump.Input.EventCount, Is.Zero);
    }

    // Characters outside the basic plane arrive as one text event of two UTF-16 units.
    [Test]
    public void TypeText_WithACharacterOutsideTheBasicPlane_ReadsBackWhole()
    {
        _injected.TypeText("\U0001F680");

        _pump.NextFrame();

        Assert.That(_pump.Input.EventAt(0).Text.ToString(), Is.EqualTo("\U0001F680"));
    }

    [Test]
    public void ComposeText_InTheFirstFrameAfterIt_ReadsBackWithItsCaretAndWhatItReplaces()
    {
        _injected.ComposeText("\u304B\u3093", caret: 2, replaced: 0);

        _pump.NextFrame();

        var composing = _pump.Input.EventAt(0);
        var kind = composing.Kind;
        var text = composing.Text.ToString();
        var caret = composing.CompositionCaret;
        var replaced = composing.CompositionReplaced;
        Assert.Multiple(() =>
        {
            Assert.That(kind, Is.EqualTo(InputEventKind.Composition));
            Assert.That(text, Is.EqualTo("\u304B\u3093"));
            Assert.That(caret, Is.EqualTo(2));
            Assert.That(replaced, Is.Zero);
        });
    }

    // goal.md's own example: the field replays this buffer, and a Left it did not see between the two
    // characters would leave "ab" where the player typed "ba".
    [Test]
    public void EventAt_ForTextAKeyAndMoreText_ReadsBackInTheOrderTheyHappened()
    {
        _injected.TypeText("a");
        _injected.PressKey(Key.Left);
        _injected.TypeText("b");

        _pump.NextFrame();

        var first = _pump.Input.EventAt(0).Text.ToString();
        var secondKind = _pump.Input.EventAt(1).Kind;
        var secondKey = _pump.Input.EventAt(1).Key;
        var third = _pump.Input.EventAt(2).Text.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.EventCount, Is.EqualTo(3));
            Assert.That(first, Is.EqualTo("a"));
            Assert.That(secondKind, Is.EqualTo(InputEventKind.KeyPress));
            Assert.That(secondKey, Is.EqualTo(Key.Left));
            Assert.That(third, Is.EqualTo("b"));
        });
    }

    // A repeat is its own kind: it moves a caret again, and it is not a new press.
    [Test]
    public void RepeatKey_InTheFirstFrameAfterIt_ReadsBackAsARepeatAndNotAPress()
    {
        _injected.PressKey(Key.Left);
        _pump.NextFrame();

        _injected.RepeatKey(Key.Left);
        _pump.NextFrame();

        var repeat = _pump.Input.EventAt(0);
        var kind = repeat.Kind;
        var key = repeat.Key;
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.EventCount, Is.EqualTo(1));
            Assert.That(kind, Is.EqualTo(InputEventKind.KeyRepeat));
            Assert.That(key, Is.EqualTo(Key.Left));
            Assert.That(_pump.Input.WasKeyPressed(Key.Left), Is.False);
        });
    }

    [Test]
    public void EventAt_PastTheEventsTheFrameCarried_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _pump.Input.EventAt(0).Kind.ToString());
    }

    // A frame that saw nothing but text saw the player do something, which is what tells a host it is not
    // sitting idle; the key and button sets are empty in such a frame.
    [Test]
    public void HasPress_InAFrameThatCarriedOnlyText_IsTrue()
    {
        _injected.TypeText("a");

        _pump.NextFrame();

        Assert.That(_pump.Input.HasPress, Is.True);
    }

    [Test]
    public void HasPress_InAFrameThatCarriedOnlyARepeat_IsTrue()
    {
        _injected.PressKey(Key.Left);
        _pump.NextFrame();

        _injected.RepeatKey(Key.Left);
        _pump.NextFrame();

        Assert.That(_pump.Input.HasPress, Is.True);
    }

    // The text of a frame's events lands in a pool the pump keeps and rewrites, so typing allocates nothing:
    // a string per typed character would be a garbage collection in the middle of play.
    [Test]
    public void NextFrame_WithTypingAndKeysEveryFrame_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => InjectAFrameOfTyping());

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void EventsDropped_InAFrameNothingOverflowed_IsZero()
    {
        _injected.TypeText("a");

        _pump.NextFrame();

        Assert.That(_pump.Input.EventsDropped, Is.Zero);
    }

    /// <summary>
    /// An SDL text event carries a pointer to text SDL frees at the next pump, so the pump copies the text
    /// out of the event rather than keeping the pointer. The injection's slot comes back the moment the pump
    /// has read it, so the next injection writes over those very bytes: a frame still reading what it was
    /// handed would read the later text here.
    /// </summary>
    [Test]
    public void EventAt_AfterTheTextItWasReadFromIsWrittenOver_StillReadsWhatWasTyped()
    {
        _injected.TypeText("a");
        _pump.NextFrame();

        _injected.TypeText("over");

        Assert.That(_pump.Input.EventAt(0).Text.ToString(), Is.EqualTo("a"));
    }

    [Test]
    public void ComposeText_WithNoCaretOrReplacementSaid_ReadsBackAsNotSaid()
    {
        _injected.ComposeText("\u304B", caret: -1, replaced: -1);

        _pump.NextFrame();

        var composing = _pump.Input.EventAt(0);
        var caret = composing.CompositionCaret;
        var replaced = composing.CompositionReplaced;
        Assert.Multiple(() =>
        {
            Assert.That(caret, Is.EqualTo(-1));
            Assert.That(replaced, Is.EqualTo(-1));
        });
    }

    // An offscreen host has no window, so there is none for text input to have been started on: text
    // injected with no window named reaches the frame all the same, which is what lets an agent type into a
    // host with no window at all (work/m5-keyboard-text-entry/progress.md, T7).
    [Test]
    public void TypeText_FromAnInjectionWithNoWindow_ReachesTheFrameAllTheSame()
    {
        var nowhere = new InjectedInput(_app);

        nowhere.TypeText("a");
        _pump.NextFrame();

        var typed = _pump.Input.EventAt(0);
        var text = typed.Text.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.EventCount, Is.EqualTo(1));
            Assert.That(text, Is.EqualTo("a"));
        });
    }

    [Test]
    public void TypeText_LongerThanATextSlotHolds_Throws()
    {
        Assert.Throws<PlatformException>(() => _injected.TypeText(new string('x', MoreCharsThanASlotHolds)));
    }

    // The slots are a real bound rather than a convention: injecting past them says so instead of writing
    // over text an event waiting for the pump still points at.
    [Test]
    public void TypeText_PastTheSlotsWaitingForThePump_Throws()
    {
        for (var slot = 0; slot < TextSlots; slot++)
        {
            _injected.TypeText("a");
        }

        Assert.Throws<PlatformException>(() => _injected.TypeText("a"));
    }

    private void InjectAFrameOfTyping()
    {
        _injected.TypeText("a");
        _injected.ComposeText("\u304B", caret: 1, replaced: 0);
        _injected.PressKey(Key.Left);
        _injected.RepeatKey(Key.Left);
        _pump.NextFrame();
    }
}
