// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// Bound actions submitted as commands: a game or a mod maps an action ID to a command type and the payload
/// one carries, and a frame the action was pressed in submits exactly one such command through the seam the
/// host wires to the session (design section 4.7). Holding what is bound submits no more: a command is an
/// order given once, not a key's state.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class ActionCommandTests
{
    private const string Title = "Economicon action command test";
    private const int Width = 320;
    private const int Height = 180;

    // Room for the largest payload these tests write, as a host passes the session's own limit in.
    private const int PayloadByteLimit = 64;

    private const long Crates = 7;

    private static readonly NamespacedId Dispatch = new($"{BindingPack.Id}:dispatch");
    private static readonly NamespacedId Fire = new($"{BindingPack.Id}:fire");
    private static readonly NamespacedId DispatchCommand = new($"{BindingPack.Id}:dispatch-crates");
    private static readonly NamespacedId FireCommand = new($"{BindingPack.Id}:fire-once");

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndInjection()
    {
        _app = VirtualGamepadApp.Create();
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

    // Every test starts from a frame with nothing waiting and nothing left down by another test.
    [SetUp]
    public void LetGoOfEveryKeyAndDrainWhateverIsWaiting()
    {
        foreach (var key in Enum.GetValues<Key>())
        {
            if (_pump.Input.IsKeyHeld(key))
            {
                _injected.ReleaseKey(key);
            }
        }

        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void SubmitWhatWasPressed_WithTheBoundKeyPressed_SubmitsOneCommandOfThatActionsType()
    {
        var bindings = Loaded(Binding("dispatch-on-space", Dispatch, "keyboard", "Space"));
        var submitted = new List<string>();
        var commands = Mapping(submitted, (Dispatch, DispatchCommand));

        _injected.PressKey(Key.Space);
        Frame(bindings, commands);

        Assert.That(submitted, Is.EqualTo([$"{DispatchCommand} payload {ThePayload}"]).AsCollection);
    }

    [Test]
    public void SubmitWhatWasPressed_WithTheBoundKeyHeldForAnotherFrame_SubmitsNoSecondCommand()
    {
        var bindings = Loaded(Binding("dispatch-on-space", Dispatch, "keyboard", "Space"));
        var submitted = new List<string>();
        var commands = Mapping(submitted, (Dispatch, DispatchCommand));

        _injected.PressKey(Key.Space);
        Frame(bindings, commands);
        Frame(bindings, commands);
        Frame(bindings, commands);

        Assert.That(submitted, Has.Count.EqualTo(1), "the key is held, and a command is given once");
    }

    [Test]
    public void SubmitWhatWasPressed_WithTheKeyPressedAndLetGoInsideOneFrame_SubmitsOneCommand()
    {
        var bindings = Loaded(Binding("dispatch-on-space", Dispatch, "keyboard", "Space"));
        var submitted = new List<string>();
        var commands = Mapping(submitted, (Dispatch, DispatchCommand));

        _injected.PressKey(Key.Space);
        _injected.ReleaseKey(Key.Space);
        Frame(bindings, commands);

        Assert.That(submitted, Has.Count.EqualTo(1), "a key pressed and let go inside one frame was pressed");
    }

    [Test]
    public void SubmitWhatWasPressed_WithNothingPressed_SubmitsNothing()
    {
        var bindings = Loaded(Binding("dispatch-on-space", Dispatch, "keyboard", "Space"));
        var submitted = new List<string>();
        var commands = Mapping(submitted, (Dispatch, DispatchCommand));

        Frame(bindings, commands);

        Assert.That(submitted, Is.Empty);
    }

    [Test]
    public void SubmitWhatWasPressed_WithOneOfTwoMappedActionsPressed_SubmitsOnlyThatActionsCommand()
    {
        var bindings = Loaded(
            Binding("dispatch-on-space", Dispatch, "keyboard", "Space"),
            Binding("fire-on-f", Fire, "keyboard", "F"));
        var submitted = new List<string>();
        var commands = Mapping(submitted, (Dispatch, DispatchCommand), (Fire, FireCommand));

        _injected.PressKey(Key.F);
        Frame(bindings, commands);

        Assert.That(submitted, Is.EqualTo([$"{FireCommand} payload {ThePayload}"]).AsCollection);
    }

    [Test]
    public void SubmitWhatWasPressed_WithAnActionNoPackBound_SubmitsNothing()
    {
        var bindings = Loaded(Binding("fire-on-f", Fire, "keyboard", "F"));
        var submitted = new List<string>();
        var commands = Mapping(submitted, (Dispatch, DispatchCommand));

        _injected.PressKey(Key.F);
        Frame(bindings, commands);

        Assert.That(submitted, Is.Empty, "nothing is bound to the action the command is mapped to");
    }

    // A screen gives a mapped command outright, with no key pressed: a click on a bound button is the other
    // way a player gives the same order, so it writes the same payload and crosses the same seam.
    [Test]
    public void Submit_AMappedAction_SubmitsOneCommandOfThatActionsType()
    {
        var submitted = new List<string>();
        var commands = Mapping(submitted, (Dispatch, DispatchCommand), (Fire, FireCommand));

        commands.Submit(Dispatch);

        Assert.That(submitted, Is.EqualTo([$"{DispatchCommand} payload {ThePayload}"]).AsCollection);
    }

    [Test]
    public void Submit_AnActionNoCommandIsMappedTo_IsRefused()
    {
        var commands = Mapping([], (Dispatch, DispatchCommand));

        var refused = Assert.Throws<ArgumentException>(() => commands.Submit(Fire));

        Assert.That(refused.Message, Does.Contain(Fire.ToString()));
    }

    [Test]
    public void Add_TheSameActionASecondTime_IsRefused()
    {
        var commands = Mapping([], (Dispatch, DispatchCommand));

        var refused = Assert.Throws<ArgumentException>(
            () => commands.Add(Dispatch, FireCommand, static payload => payload.WriteInt64(Crates)));

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain(Dispatch.ToString()));
            Assert.That(refused.Message, Does.Contain(DispatchCommand.ToString()));
            Assert.That(commands.Count, Is.EqualTo(1));
        });
    }

    // The bytes a mapped action's payload writer writes, written here by the same writer a host uses: what
    // the submission must be handed, and nothing around it.
    private static string ThePayload => Convert.ToHexString(PayloadOfOneDispatch().Written);

    private static ByteWriter PayloadOfOneDispatch()
    {
        var payload = new ByteWriter(PayloadByteLimit);
        payload.WriteInt64(Crates);
        return payload;
    }

    /// <summary>One binding def as a pack writes it.</summary>
    private static string Binding(string name, NamespacedId action, string device, string input) =>
        $$"""
          {
            "type": "{{InputBindings.DefType}}",
            "id": "{{BindingPack.Id}}:{{name}}",
            "action": "{{action}}",
            "device": "{{device}}",
            "input": "{{input}}"
          }
          """;

    private static InputBindings Loaded(params string[] defs)
    {
        using var pack = BindingPack.Holding($"[{string.Join(',', defs)}]");
        var bindings = new InputBindings();
        var load = pack.LoadInto(bindings);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return bindings;
    }

    // What a host wires: each mapped action writes the same payload, and the submission writes down the
    // command type and the bytes it was handed rather than reaching a session, so these tests read exactly
    // what crossed the seam.
    private static ActionCommands Mapping(
        List<string> submitted, params (NamespacedId Action, NamespacedId Command)[] mapped)
    {
        var commands = new ActionCommands(
            (type, payload) => submitted.Add($"{type} payload {Convert.ToHexString(payload)}"),
            PayloadByteLimit);
        foreach (var (action, command) in mapped)
        {
            commands.Add(action, command, static payload => payload.WriteInt64(Crates));
        }

        return commands;
    }

    // One frame of a host's loop: pump, resolve the bindings, submit what was pressed.
    private void Frame(InputBindings bindings, ActionCommands commands)
    {
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        commands.SubmitWhatWasPressed(bindings);
    }
}
