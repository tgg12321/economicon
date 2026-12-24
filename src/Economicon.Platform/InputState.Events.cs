// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// The frame's keyboard in the order it happened: the text the system made of the keys, an input method's
/// composition, and the key presses and repeats between them. A field replays this rather than the key sets,
/// because typing a, pressing Left and typing b leaves ba, which the sets cannot tell from ab
/// (work/m5-keyboard-text-entry/progress.md, T1).
/// </summary>
public sealed unsafe partial class InputState
{
    // A frame of real play carries single figures of either: a person types under twenty characters a second,
    // the system repeats a held key at tens a second, and a frame at 144 fps is 6.9 ms. The headroom is for an
    // input method committing a sentence at once, and 2,048 chars is eight times the field limit of this goal.
    private const int MostEventsAFrameHolds = 64;
    private const int MostCharsAFrameHolds = 2048;

    // What an input method did not say about its composition: a caret nowhere and nothing replaced.
    private const int NotSaid = -1;

    private readonly StoredEvent[] _events = new StoredEvent[MostEventsAFrameHolds];
    private readonly char[] _eventText = new char[MostCharsAFrameHolds];

    private int _eventCount;
    private int _eventTextLength;
    private bool _saidEventsWereDropped;

    /// <summary>How many things the keyboard did over this frame, text, keys and composition together.</summary>
    public int EventCount => _eventCount;

    /// <summary>
    /// How many of them the frame's buffer had no room for and dropped. The oldest are the ones kept, so a
    /// frame that overflowed is a frame whose last events are missing, and it says so once in the log.
    /// </summary>
    public int EventsDropped { get; private set; }

    /// <summary>The event at that place in the order they happened, counting from the first of the frame.</summary>
    /// <param name="index">Which one, from 0 to <see cref="EventCount"/> less one.</param>
    /// <exception cref="ArgumentOutOfRangeException">The frame carried no event there.</exception>
    public InputEvent EventAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _eventCount);

        var stored = _events[index];
        return new InputEvent(
            stored.Kind,
            new ReadOnlySpan<char>(_eventText, stored.TextStart, stored.TextLength),
            stored.Key,
            stored.CompositionCaret,
            stored.CompositionReplaced);
    }

    private void ForgetTheEventsOfTheLastFrame()
    {
        _eventCount = 0;
        _eventTextLength = 0;
        EventsDropped = 0;
        _saidEventsWereDropped = false;
    }

    private void ApplyTypedText(SDL_TextInputEvent* typed) =>
        KeepTheText(InputEventKind.TypedText, typed->windowID, typed->text, NotSaid, NotSaid);

    private void ApplyComposition(SDL_TextEditingEvent* composing) =>
        KeepTheText(
            InputEventKind.Composition, composing->windowID, composing->text, composing->start, composing->length);

    private void KeepTheText(InputEventKind kind, SDL_WindowID window, byte* utf8, int caret, int replaced)
    {
        // The slot an injection claimed comes back whether or not the text is kept, so an event dropped here
        // leaks none of the arena. SDL's own text is not in the arena and is left for SDL to free.
        _app.ReleaseInjectedText(utf8);

        // SDL makes these events for a window that asked for text and no other, but an injected one arrives
        // whichever way the window is set, so the pump applies the same gate itself. An event naming no
        // window at all is one injected into a host that has none: there is no window to have started text
        // input on, so the frame keeps it and the interface decides where it lands.
        if (window != default && !TextInputStartedFor(window))
        {
            return;
        }

        var bytes = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(utf8);
        var chars = Encoding.UTF8.GetCharCount(bytes);
        if (_eventCount == MostEventsAFrameHolds || _eventTextLength + chars > MostCharsAFrameHolds)
        {
            DropTheEvent();
            return;
        }

        Encoding.UTF8.GetChars(bytes, _eventText.AsSpan(_eventTextLength));
        _events[_eventCount++] = new StoredEvent(kind, Key.Unknown, _eventTextLength, chars, caret, replaced);
        _eventTextLength += chars;
    }

    private void KeepTheKey(InputEventKind kind, Key key)
    {
        if (_eventCount == MostEventsAFrameHolds)
        {
            DropTheEvent();
            return;
        }

        _events[_eventCount++] = new StoredEvent(kind, key, _eventTextLength, 0, NotSaid, NotSaid);
    }

    private void DropTheEvent()
    {
        EventsDropped++;

        if (_log is not null && !_saidEventsWereDropped)
        {
            EventsOverflowed(_log, MostEventsAFrameHolds, Frame);
            _saidEventsWereDropped = true;
        }
    }

    private static bool TextInputStartedFor(SDL_WindowID id)
    {
        var window = SDL_GetWindowFromID(id);
        return window is not null && SDL_TextInputActive(window);
    }

    // What the frame's buffer holds of one event. The text itself sits in the frame's one char pool, so a
    // text event is a value of this size like any other and a frame allocates nothing.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct StoredEvent(
        InputEventKind Kind, Key Key, int TextStart, int TextLength, int CompositionCaret, int CompositionReplaced);
}
