// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// A frame whose keyboard buffer overflows: it keeps the oldest events, counts the rest and says so once
/// (work/m5-keyboard-text-entry/goal.md, *Approach*, "Order of events").
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class TextInputOverflowTests
{
    private const string Title = "Economicon text overflow test";
    private const int Width = 320;
    private const int Height = 180;

    // The buffer's own two limits, which nothing public reports: the test presses past them on purpose.
    private const int MostEventsAFrameHolds = 64;
    private const int MostCharsAFrameHolds = 2048;

    private const int CharsPerText = 500;

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;
    private MemoryStream _written;
    private JsonLinesLog _log;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowAPumpThatLogsAndInjection()
    {
        _app = new App(createGpuDevice: false);
        _window = new Window(_app, Title, Width, Height);
        _written = new MemoryStream();

        // Warning and above only, so the one line this fixture looks for is the only line the log can hold:
        // everything the pump says about a window or a key is Information or lower.
        _log = new JsonLinesLog(_written, world: 0, LogLevel.Warning);
        _pump = new EventPump(_app, _log.CreateLogger("input"));
        _injected = new InjectedInput(_window);
    }

    [OneTimeTearDown]
    public void DisposeTheLogTheWindowAndTheApp()
    {
        _log.Dispose();
        _written.Dispose();
        _window.Dispose();
        _app.Dispose();
    }

    [SetUp]
    public void StartTextInputAndDrainWhateverIsWaiting()
    {
        _window.StartTextInput();
        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void EventAt_InAFrameOfMoreKeysThanTheBufferHolds_KeepsTheOldestAndCountsTheRest()
    {
        InjectKeyPresses(MostEventsAFrameHolds + 3);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.EventCount, Is.EqualTo(MostEventsAFrameHolds));
            Assert.That(_pump.Input.EventsDropped, Is.EqualTo(3));
        });
    }

    // The text of a frame's events shares one pool, so a frame may run out of room for text while it still
    // has room for events.
    [Test]
    public void EventAt_InAFrameOfMoreTextThanThePoolHolds_KeepsTheOldestAndCountsTheRest()
    {
        var texts = (MostCharsAFrameHolds / CharsPerText) + 1;
        InjectTexts(new string('x', CharsPerText), texts);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.EventCount, Is.EqualTo(texts - 1));
            Assert.That(_pump.Input.EventsDropped, Is.EqualTo(1));
        });
    }

    // One line for the frame, not one for each event it dropped: a frame that overflowed over and over would
    // otherwise bury the log it is meant to show up in.
    [Test]
    public void NextFrame_WhenTheBufferOverflowed_SaysSoOnceForTheFrame()
    {
        _log.Flush();
        var before = _log.LinesWritten;
        InjectKeyPresses(MostEventsAFrameHolds + 6);

        _pump.NextFrame();
        _log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.EventsDropped, Is.EqualTo(6));
            Assert.That(_log.LinesWritten - before, Is.EqualTo(1));
        });
    }

    // The buffer belongs to the frame, so the frame after an overflow starts with room again.
    [Test]
    public void EventsDropped_InTheFrameAfterAnOverflow_IsZeroAgain()
    {
        InjectKeyPresses(MostEventsAFrameHolds + 1);
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.That(_pump.Input.EventsDropped, Is.Zero);
    }

    private void InjectKeyPresses(int presses)
    {
        for (var press = 0; press < presses; press++)
        {
            _injected.PressKey(Key.A);
        }
    }

    private void InjectTexts(string text, int times)
    {
        for (var at = 0; at < times; at++)
        {
            _injected.TypeText(text);
        }
    }
}
