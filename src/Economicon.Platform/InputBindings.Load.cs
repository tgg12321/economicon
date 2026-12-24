// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// The loading half of the binding table: reading a load's binding defs, and the faults a def that names
/// nothing the engine has leaves behind. Nothing here runs on a frame.
/// </summary>
public sealed partial class InputBindings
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

    private const string ModifiersField = "modifiers";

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
        _byInput = [];
        if (defs.IsDefaultOrEmpty)
        {
            return;
        }

        var reported = faults.Count;
        var read = new List<(NamespacedId Action, BoundInput Kind, int Code, KeyModifier Modifiers)>();
        foreach (var def in defs)
        {
            if (def.Value is InputBindingDef binding
                && TryReadTheAction(def, binding, faults, out var action)
                && TryReadTheInput(def, binding, faults, out var what)
                && TryReadTheModifiers(def, binding, faults, out var modifiers))
            {
                read.Add((action, what.Kind, what.Code, modifiers));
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
                Array.BinarySearch(_actions, binding.Action), binding.Kind, binding.Code, binding.Modifiers)),
        ];

        // The order a frame walks the bindings in: every binding on one input together, the one naming the
        // most modifiers first, so the longest match held is the first the walk meets. The declared order
        // of _bindings is left alone, because that is the order a pack wrote and what TryKey answers from.
        _byInput =
        [
            .. Enumerable.Range(0, _bindings.Length).OrderBy(at => _bindings[at].Kind)
                .ThenBy(at => _bindings[at].Code)
                .ThenByDescending(at => _bindings[at].ModifierCount)
                .ThenBy(at => at),
        ];
    }

    // A modifier a def names is one of a closed set, so the fault names the whole set rather than an example.
    private bool TryReadTheModifiers(
        BoundDef def, InputBindingDef binding, ICollection<ContentError> faults, out KeyModifier modifiers)
    {
        modifiers = KeyModifier.None;
        if (binding.Modifiers is not { Length: > 0 } named)
        {
            return true;
        }

        foreach (var name in named)
        {
            var found = Array.FindIndex(
                _modifierNames, pair => string.Equals(pair.Name, name, StringComparison.Ordinal));
            if (found < 0)
            {
                faults.Add(Fault(
                    def,
                    ModifiersField,
                    $"'{name}' is no modifier the engine reads. A modifier is "
                        + $"{string.Join(", ", _modifierNames[..^1].Select(pair => $"'{pair.Name}'"))} or "
                        + $"'{_modifierNames[^1].Name}'."));
                return false;
            }

            modifiers |= _modifierNames[found].Modifier;
        }

        return true;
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

            // The mouse's buttons and its wheel are named together, as a gamepad's are below: no name is in
            // both sets, which InputBindingTests.MouseButtonsAndTheWheel_ShareNoName holds.
            case Mouse:
                if (_mouseButtons.TryGetValue(binding.Input, out var button))
                {
                    what = (BoundInput.MouseButton, button);
                    return true;
                }

                return TryName(
                    def, binding, _mouseWheel, BoundInput.MouseWheel, "a mouse button or wheel turn", faults, out what);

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
}
