// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// The bindings a load's packs declared, and what the actions they name looked like over the latest frame.
/// A host loads it once (<see cref="Load"/>, which is a loading stage of its own so a binding that names
/// nothing is a fault of the load), resolves it against every frame's input state
/// (<see cref="Resolve"/>) and reads an action by its ID (<see cref="Action"/>). Resolving a frame allocates
/// nothing: the table and the states are built when the content loads and only rewritten after that.
/// </summary>
public sealed class InputBindings
{
    // The three devices a binding def may name, as a def file writes them. A device is a part of the
    // machine and not content, so a closed set of them is the whole set.
    private const string Keyboard = "keyboard";

    private const string Mouse = "mouse";

    private const string Gamepad = "gamepad";

    // The member of each input enum that stands for "whatever the system reported is not one we name", so no
    // binding may name it.
    private const string NoInput = "Unknown";

    // The fields a fault is about, as a def file writes them: the loader keeps a field's place under the
    // name the file used, so an error can point at the value and not only at the def.
    private const string ActionField = "action";

    private const string DeviceField = "device";

    private const string InputField = "input";

    private readonly Dictionary<string, int> _keys = Named<Key>(static key => (int)key);

    private readonly Dictionary<string, int> _mouseButtons = Named<MouseButton>(static button => (int)button);

    private readonly Dictionary<string, int> _gamepadButtons =
        Named<GamepadButton>(static button => (int)button);

    private readonly Dictionary<string, int> _gamepadAxes = Named<GamepadAxis>(static axis => (int)axis);

    // The actions the bindings name, sorted, so one is found by its ID without a hash table and without the
    // order depending on anything the process did before.
    private NamespacedId[] _actions = [];

    // What each of those actions looked like over the latest frame, by the same index.
    private Resolved[] _state = [];

    // Every binding, in the order the packs declared them, each pointing at its action's index.
    private Binding[] _bindings = [];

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
    /// Reads the binding defs of a load into this table, as a loading stage: a def whose action is not named
    /// <c>pack:name</c>, or whose device or input names nothing the engine has, is reported with the pack,
    /// file and line of that value, and a load that reported anything leaves the table empty, because
    /// nothing loads from content a stage refused.
    /// </summary>
    /// <param name="defs">Every def of the pack set, bound, in load order.</param>
    /// <param name="faults">Where the stage reports what it finds.</param>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);

        _actions = [];
        _state = [];
        _bindings = [];
        if (defs.IsDefaultOrEmpty)
        {
            return;
        }

        var reported = faults.Count;
        var read = new List<(NamespacedId Action, BoundInput Kind, int Code)>();
        foreach (var def in defs)
        {
            if (def.Value is InputBindingDef binding
                && TryReadTheAction(def, binding, faults, out var action)
                && TryReadTheInput(def, binding, faults, out var what))
            {
                read.Add((action, what.Kind, what.Code));
            }
        }

        if (faults.Count > reported)
        {
            return;
        }

        _actions = [.. read.Select(static binding => binding.Action).Distinct().Order()];
        _state = new Resolved[_actions.Length];
        _bindings =
        [
            .. read.Select(binding => new Binding(
                Array.BinarySearch(_actions, binding.Action), binding.Kind, binding.Code)),
        ];
    }

    /// <summary>
    /// Resolves every bound action from the frame's input state, which a host does once a frame, after the
    /// pump. Allocates nothing.
    /// </summary>
    public void Resolve(InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);

        for (var at = 0; at < _state.Length; at++)
        {
            _state[at].BeginFrame();
        }

        foreach (var binding in _bindings)
        {
            ReadInto(ref _state[binding.Action], binding, input);
        }

        for (var at = 0; at < _state.Length; at++)
        {
            _state[at].EndFrame();
        }
    }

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

    // Every name of an input enum but the one standing for an input the engine does not name, as the name
    // the frame's input state writes for it.
    private static Dictionary<string, int> Named<TInput>(Func<TInput, int> number)
        where TInput : struct, Enum
    {
        var names = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var value in Enum.GetValues<TInput>())
        {
            var name = Enum.GetName(value);
            if (name is not null && !string.Equals(name, NoInput, StringComparison.Ordinal))
            {
                names.Add(name, number(value));
            }
        }

        return names;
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

            // Every pad of the frame, not only the connected ones: a pad pulled out releases what it held,
            // which is the frame a bound action goes off in. Which player holds which pad is the host's.
            case BoundInput.GamepadButton:
                var padButton = (GamepadButton)binding.Code;
                for (var at = 0; at < input.GamepadCount; at++)
                {
                    var pad = input.GamepadAt(at);
                    action.Button(
                        pad.IsButtonHeld(padButton),
                        pad.WasButtonPressed(padButton),
                        pad.WasButtonReleased(padButton));
                }

                break;

            case BoundInput.GamepadAxis:
                var axis = (GamepadAxis)binding.Code;
                for (var at = 0; at < input.GamepadCount; at++)
                {
                    action.Axis(input.GamepadAt(at).Axis(axis));
                }

                break;

            default:
                throw new PlatformException($"No input kind {binding.Kind} is read into an action.");
        }
    }

    // An action is named as every ID is, and only this stage reads the name, because an action is no def a
    // reference could be resolved to.
    private static bool TryReadTheAction(
        BoundDef def, InputBindingDef binding, ICollection<ContentError> faults, out NamespacedId action)
    {
        if (NamespacedId.ReasonItIsNotAnId(binding.Action) is { } reason)
        {
            action = default;
            faults.Add(Fault(
                def, ActionField, $"'{binding.Action}' is no action: an action is named 'pack:name', and {reason}."));
            return false;
        }

        action = new NamespacedId(binding.Action);
        return true;
    }

    private bool TryReadTheInput(
        BoundDef def, InputBindingDef binding, ICollection<ContentError> faults, out (BoundInput Kind, int Code) what)
    {
        switch (binding.Device)
        {
            case Keyboard:
                return TryName(def, binding, _keys, BoundInput.Key, "a key", faults, out what);

            case Mouse:
                return TryName(def, binding, _mouseButtons, BoundInput.MouseButton, "a mouse button", faults, out what);

            // A gamepad's buttons and its sticks and triggers are named together: no name is in both sets,
            // which InputBindingTests.GamepadButtonsAndAxes_ShareNoName holds, so one field names either
            // and the engine knows from the name which it got.
            case Gamepad:
                if (_gamepadButtons.TryGetValue(binding.Input, out var padButton))
                {
                    what = (BoundInput.GamepadButton, padButton);
                    return true;
                }

                return TryName(
                    def, binding, _gamepadAxes, BoundInput.GamepadAxis, "a gamepad button, stick or trigger",
                    faults, out what);

            default:
                what = default;
                faults.Add(Fault(
                    def,
                    DeviceField,
                    $"'{binding.Device}' is no device the engine reads. A binding is on '{Keyboard}', "
                        + $"'{Mouse}' or '{Gamepad}'."));
                return false;
        }
    }

    private static bool TryName(
        BoundDef def,
        InputBindingDef binding,
        Dictionary<string, int> names,
        BoundInput kind,
        string whatItWouldBe,
        ICollection<ContentError> faults,
        out (BoundInput Kind, int Code) what)
    {
        if (names.TryGetValue(binding.Input, out var code))
        {
            what = (kind, code);
            return true;
        }

        what = default;
        faults.Add(Fault(
            def,
            InputField,
            $"'{binding.Input}' is not {whatItWouldBe} the engine names. An input is named as the frame's "
                + $"input state names it in its JSON, such as '{SomeNameIn(names)}'."));
        return false;
    }

    // One name of the set the binding should have named, for the message to show the shape of a name rather
    // than list every one of them.
    private static string SomeNameIn(Dictionary<string, int> names) => names.Keys.Order(StringComparer.Ordinal).First();

    private static ContentError Fault(BoundDef def, string field, string message) =>
        new(ContentErrorKind.WrongFieldType, ContentStage.Checks, def.WhereOf(field) ?? def.Where, message)
        {
            Ids = [def.Id.ToString()],
        };

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Binding(int Action, BoundInput Kind, int Code);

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
