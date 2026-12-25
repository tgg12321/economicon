// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// The bindings a load's packs declared, and what the actions they name looked like over the latest frame.
/// A host loads it once (<see cref="Load"/>, which is a loading stage of its own so a binding that names
/// nothing is a fault of the load), resolves it against every frame's input state
/// (<see cref="Resolve"/>) and reads an action by its ID (<see cref="Action"/>). Resolving a frame allocates
/// nothing: the table and the states are built when the content loads and only rewritten after that.
/// </summary>
public sealed partial class InputBindings
{
    // Where the player's own keys live, if anywhere: the registry a save writes and a start reads back. A
    // table made without one has the packs' bindings and nothing else, which every tool and test that never
    // rebinds anything wants.
    private readonly PlayerSettings? _player;

    private readonly Dictionary<string, int> _keys = Named<Key>(static key => (int)key);

    private readonly Dictionary<string, int> _mouseButtons = Named<MouseButton>(static button => (int)button);

    private readonly Dictionary<string, int> _mouseWheel = Named<MouseWheel>(static turn => (int)turn);

    private readonly Dictionary<string, int> _gamepadButtons =
        Named<GamepadButton>(static button => (int)button);

    private readonly Dictionary<string, int> _gamepadAxes = Named<GamepadAxis>(static axis => (int)axis);

    // The keys the game was already acting on when the interface took the keyboard, which stay with the game
    // until they come up, and a set to work the next frame's out in. Both are built once, so resolving a
    // frame still allocates nothing.
    private readonly KeySet _keptByTheGame = new();
    private readonly KeySet _heldOnTheGame = new();

    // The actions the bindings name, sorted, so one is found by its ID without a hash table and without the
    // order depending on anything the process did before.
    private NamespacedId[] _actions = [];

    // What each of those actions looked like over the latest frame, by the same index.
    private Resolved[] _state = [];

    // Every binding, in the order the packs declared them, each pointing at its action's index.
    private Binding[] _bindings = [];

    // The same bindings as the packs declared them, before the player's own keys were laid over them: kept
    // so that a rebinding or a reset rebuilds what a frame walks without loading the content again.
    private Declared[] _asDeclared = [];

    // The same bindings as places in _bindings, gathered by the input they are on and, within an input, the
    // one naming the most modifiers first. Built when the content loads, so a frame walks it as it is.
    private int[] _byInput = [];

    /// <summary>
    /// Takes the registry a rebinding is kept in, so that <see cref="Rebind"/> is saved with the player's
    /// other settings and acts again at the next start. With none, the table holds what the packs declared
    /// and a rebinding is refused.
    /// </summary>
    /// <param name="player">The run's player settings, read from the player's folder before the packs load.</param>
    public InputBindings(PlayerSettings? player = null) => _player = player;

    /// <summary>
    /// The def type ID the engine's binding def is registered under: what a def file writes in its
    /// <c>type</c> field, in the engine's own pack.
    /// </summary>
    public static NamespacedId DefType => new("engine:input-binding");

    /// <summary>How many actions the loaded bindings name.</summary>
    public int ActionCount => _actions.Length;

    /// <summary>
    /// The action at a place in this table, from 0 to <see cref="ActionCount"/> - 1, in the order their IDs
    /// sort: how whatever shows a frame's input walks the actions.
    /// </summary>
    public NamespacedId ActionAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _actions.Length);

        return _actions[index];
    }

    /// <summary>
    /// Resolves every bound action from the frame's input state, which a host does once a frame, after the
    /// pump and after asking its interface what it took of the frame (<paramref name="taken"/>). What the
    /// interface took reads as though nothing touched it, so an action bound to both a mouse button and a
    /// key still answers to the key while the interface holds the pointer. Allocates nothing.
    /// </summary>
    public void Resolve(InputState input, TakenInput taken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        for (var at = 0; at < _state.Length; at++)
        {
            _state[at].BeginFrame();
        }

        var next = 0;
        while (next < _byInput.Length)
        {
            next = ReadOneInput(next, input, taken);
        }

        // Which keys the game keeps through the next frame's claim: the ones it kept through this one and
        // still holds, and whatever else is held that the interface did not take. A key let go of leaves
        // here rather than before the read, so the frame it came up in still gives the game its release
        // (goal.md of work/m5-keyboard-text-entry, *Approach*, "Claiming").
        _keptByTheGame.KeepOnlyThoseIn(input.KeysHeld);
        _heldOnTheGame.Clear();
        _heldOnTheGame.AddAllOf(input.KeysHeld);
        _heldOnTheGame.RemoveAllOf(taken.KeysTaken);
        _keptByTheGame.AddAllOf(_heldOnTheGame);

        for (var at = 0; at < _state.Length; at++)
        {
            _state[at].EndFrame();
        }
    }

    /// <summary>
    /// Reads the run of bindings on one input, starting at <paramref name="from"/> in the gathered order,
    /// and answers where the next input's run starts. Of the bindings on that input, only those naming as
    /// many held modifiers as the most any of them holds act: that is what keeps Shift+Tab from also firing
    /// whatever bare Tab is bound to. Allocates nothing.
    /// </summary>
    private int ReadOneInput(int from, InputState input, TakenInput taken)
    {
        var first = _bindings[_byInput[from]];
        var past = from;
        while (past < _byInput.Length && OnTheSameInput(_bindings[_byInput[past]], first))
        {
            past++;
        }

        if (taken.PointerIsTaken && first.Kind is BoundInput.MouseButton or BoundInput.MouseWheel)
        {
            return past;
        }

        if (first.Kind == BoundInput.Key && TheInterfaceHasThisKey(taken, (Key)first.Code))
        {
            return past;
        }

        // The run is ordered by how many modifiers each names, most first, so the first one whose modifiers
        // are held says how long a match this frame allows on this input.
        var longest = -1;
        for (var at = from; at < past; at++)
        {
            if (Held(_bindings[_byInput[at]].Modifiers, input))
            {
                longest = _bindings[_byInput[at]].ModifierCount;
                break;
            }
        }

        for (var at = from; at < past && longest >= 0; at++)
        {
            var binding = _bindings[_byInput[at]];
            if (binding.ModifierCount < longest)
            {
                break;
            }

            // Two bindings may name as many modifiers as each other and not the same ones, so each is still
            // asked whether this frame held its own.
            if (Held(binding.Modifiers, input))
            {
                ReadInto(ref _state[binding.Action], binding, input);
            }
        }

        return past;
    }

    // Whether this key is the interface's over this frame rather than the game's: it named the key, and the
    // game was not already acting on a press of it when the interface took the keyboard.
    private bool TheInterfaceHasThisKey(TakenInput taken, Key key) =>
        taken.KeysTaken is { } keys && keys.Contains(key) && !_keptByTheGame.Contains(key);

    private static bool OnTheSameInput(Binding binding, Binding other) =>
        binding.Kind == other.Kind && binding.Code == other.Code;

    /// <summary>
    /// What the action looked like over the latest frame resolved. An action no loaded binding names reads
    /// off and zero, so a host asks for its own actions without knowing which of them a pack bound.
    /// </summary>
    public ActionState Action(NamespacedId action)
    {
        var at = Array.BinarySearch(_actions, action);
        if (at < 0)
        {
            return default;
        }

        ref readonly var resolved = ref _state[at];
        return new ActionState(resolved.Held, resolved.Pressed, resolved.Released, resolved.Value);
    }

    /// <summary>
    /// Which key a pack bound the action to, false when no loaded binding names it with a key. A program
    /// that has to name the key itself, to show a player which one acts or to press it for a test capture,
    /// asks here instead of hard-coding it, so a mod rebinding the action moves that program with it.
    /// </summary>
    public bool TryKey(NamespacedId action, out Key key)
    {
        var at = Array.BinarySearch(_actions, action);
        if (at >= 0)
        {
            foreach (var binding in _bindings)
            {
                if (binding.Action == at && binding.Kind == BoundInput.Key)
                {
                    key = (Key)binding.Code;
                    return true;
                }
            }
        }

        key = Key.Unknown;
        return false;
    }

    /// <summary>
    /// Which action one key fires on this frame's held modifiers, false when no loaded binding is on it with
    /// its modifiers held. Of the bindings on that key the one naming the most held modifiers answers, as
    /// <see cref="Resolve"/> chooses between them, so Tab names moving the focus on and Shift and Tab names
    /// moving it back. The key itself need not still be down: whatever replays a frame's ordered key events
    /// asks about events that have already happened, because an action's state over a whole frame cannot
    /// tell one repeat of a held key from the next, and the interface's navigation is driven by those
    /// repeats. Where two bindings name as many held modifiers as each other, the first the packs declared
    /// answers. Allocates nothing.
    /// </summary>
    public bool TryAction(Key key, InputState input, out NamespacedId action)
    {
        ArgumentNullException.ThrowIfNull(input);

        // The gathered order puts the bindings on one input together and the one naming the most modifiers
        // first, so the first match on this key is the one the frame would have acted on.
        foreach (var at in _byInput)
        {
            var binding = _bindings[at];
            if (binding.Kind == BoundInput.Key
                && binding.Code == (int)key
                && Held(binding.Modifiers, input))
            {
                action = _actions[binding.Action];
                return true;
            }
        }

        action = default;
        return false;
    }

    private static void ReadInto(ref Resolved action, Binding binding, InputState input)
    {
        switch (binding.Kind)
        {
            case BoundInput.Key:
                var key = (Key)binding.Code;
                action.Button(input.IsKeyHeld(key), input.WasKeyPressed(key), input.WasKeyReleased(key));
                break;

            case BoundInput.MouseButton:
                var button = (MouseButton)binding.Code;
                action.Button(
                    input.IsMouseButtonHeld(button),
                    input.WasMouseButtonPressed(button),
                    input.WasMouseButtonReleased(button));
                break;

            // A notch is an impulse and not a button: the action is pressed in each frame the wheel turned
            // that way and is never held, so a player cannot hold the wheel over the way a key is held. How
            // far it turned is the action's value, as a stick's push is.
            case BoundInput.MouseWheel:
                var notches = (MouseWheel)binding.Code == MouseWheel.WheelUp ? input.WheelY : -input.WheelY;
                if (notches > 0)
                {
                    action.Button(held: false, pressed: true, released: false);
                    action.Axis(notches);
                }

                break;

            case BoundInput.GamepadButton:
            case BoundInput.GamepadAxis:
                ReadPadsInto(ref action, binding, input);
                break;

            default:
                throw new PlatformException($"No input kind {binding.Kind} is read into an action.");
        }
    }

    // Every pad of the frame, not only the connected ones: a pad pulled out releases what it held, which is
    // the frame a bound action goes off in. Which player holds which pad is the host's.
    private static void ReadPadsInto(ref Resolved action, Binding binding, InputState input)
    {
        if (binding.Kind == BoundInput.GamepadAxis)
        {
            var axis = (GamepadAxis)binding.Code;
            for (var at = 0; at < input.GamepadCount; at++)
            {
                action.Axis(input.GamepadAt(at).Axis(axis));
            }

            return;
        }

        var padButton = (GamepadButton)binding.Code;
        for (var at = 0; at < input.GamepadCount; at++)
        {
            var pad = input.GamepadAt(at);
            action.Button(
                pad.IsButtonHeld(padButton), pad.WasButtonPressed(padButton), pad.WasButtonReleased(padButton));
        }
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Binding(int Action, BoundInput Kind, int Code, KeyModifier Modifiers)
    {
        /// <summary>How many modifiers the binding names, which decides its input against the others on it.</summary>
        public int ModifierCount { get; } = Count(Modifiers);
    }

    // One action's frame, written in place: the bindings that name it are read into it one by one, and what
    // the frame came to is worked out once they all have been.
    [StructLayout(LayoutKind.Auto)]
    private struct Resolved
    {
        public bool Held;
        public bool Pressed;
        public bool Released;
        public float Value;

        private bool _anyPressed;
        private bool _anyReleased;
        private bool _pressedAgain;
        private bool _heldThroughout;
        private bool _heldLastFrame;

        public void BeginFrame()
        {
            Held = false;
            Value = 0;
            _anyPressed = false;
            _anyReleased = false;
            _pressedAgain = false;
            _heldThroughout = false;
        }

        /// <summary>Reads one key or button bound to the action, of which there may be several.</summary>
        public void Button(bool held, bool pressed, bool released)
        {
            Held |= held;
            _anyPressed |= pressed;
            _anyReleased |= released;
            _pressedAgain |= held && released && pressed;
            _heldThroughout |= held && !released && !pressed;
            if (held && Value < 1)
            {
                Value = 1;
            }
        }

        /// <summary>Reads one stick or trigger bound to the action: the furthest pushed of them wins.</summary>
        public void Axis(float value)
        {
            if (MathF.Abs(value) > MathF.Abs(Value))
            {
                Value = value;
            }
        }

        public void EndFrame()
        {
            // Pressed is not simply "something went down": a second key going down while the first is still
            // held does not press the action again. Released is not simply "something came up": letting one
            // of two held keys go leaves the action on. A key pushed and let go inside one frame is both
            // pressed and released and was never held, as a key itself is (InputState.WasKeyPressed).
            // A release and fresh press of the same button can also end down. Another binding
            // held throughout the pump keeps the action on across that interruption.
            Pressed = (_anyPressed && !_heldLastFrame) || (_pressedAgain && !_heldThroughout);
            Released = _anyReleased && !Held;
            _heldLastFrame = Held;
        }
    }
}
