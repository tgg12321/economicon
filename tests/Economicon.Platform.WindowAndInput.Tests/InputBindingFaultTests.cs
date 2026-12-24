// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// What a binding def nobody can act on does: it fails the load with the pack, the file and the line of the
/// value that is wrong, so a modder is told where to look (design section 7). Nothing here opens a window or
/// starts SDL: a pack is read and bound without either.
/// </summary>
public class InputBindingFaultTests
{
    // One def, every field on a line of its own, so each test can say which line its fault is on.
    private const int DefLine = 2;
    private const int ActionLine = 5;
    private const int DeviceLine = 6;
    private const int InputLine = 7;
    private const int ModifiersLine = 8;

    [Test]
    public void Load_ABindingNamingAKeyTheEngineDoesNotHave_FailsOnTheLineOfTheInput()
    {
        var load = Loading(device: "keyboard", input: "Wwww");

        var fault = TheOneFault(load);
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Checks));
            Assert.That(fault.Where.Pack, Is.EqualTo(BindingPack.Id));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/bindings.json"));
            Assert.That(fault.Where.Line, Is.EqualTo(InputLine));
            Assert.That(fault.Message, Does.Contain("'Wwww'").And.Contain("not a key"));
        });
    }

    [Test]
    public void Load_ABindingNamingAGamepadControlTheEngineDoesNotHave_FailsOnTheLineOfTheInput()
    {
        var load = Loading(device: "gamepad", input: "Paddle1");

        var fault = TheOneFault(load);
        Assert.Multiple(() =>
        {
            Assert.That(fault.Where.Line, Is.EqualTo(InputLine));
            Assert.That(fault.Message, Does.Contain("'Paddle1'").And.Contain("gamepad button, stick or trigger"));
        });
    }

    [Test]
    public void Load_ABindingOnADeviceTheEngineDoesNotRead_FailsOnTheLineOfTheDevice()
    {
        var load = Loading(device: "steering-wheel", input: "W");

        var fault = TheOneFault(load);
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Checks));
            Assert.That(fault.Where.Line, Is.EqualTo(DeviceLine));
            Assert.That(fault.Message, Does.Contain("'steering-wheel'").And.Contain("keyboard"));
        });
    }

    [Test]
    public void Load_ABindingWhoseActionIsNotNamedPackThenName_FailsOnTheLineOfTheAction()
    {
        var load = Loading(device: "keyboard", input: "W", action: "walk");

        var fault = TheOneFault(load);
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Checks));
            Assert.That(fault.Where.Line, Is.EqualTo(ActionLine));
        });
    }

    [Test]
    public void Load_ABindingThatNamesNoInputAtAll_FailsSayingTheFieldIsMissing()
    {
        using var pack = BindingPack.Holding($$"""
            [
              {
                "type": "{{InputBindings.DefType}}",
                "id": "{{BindingPack.Id}}:walk-on-w",
                "action": "{{BindingPack.Id}}:walk",
                "device": "keyboard"
              }
            ]
            """);
        var bindings = new InputBindings();

        var load = pack.LoadInto(bindings);

        var fault = TheOneFault(load);
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingField));
            Assert.That(fault.Where.Pack, Is.EqualTo(BindingPack.Id));
            Assert.That(fault.Where.Line, Is.EqualTo(DefLine), "the line the def opens on");
            Assert.That(fault.Message, Does.Contain("input"));
        });
    }

    [Test]
    public void Load_ABindingNamingAModifierTheEngineDoesNotRead_FailsOnTheLineOfTheModifiers()
    {
        using var pack = BindingPack.Holding($$"""
            [
              {
                "type": "{{InputBindings.DefType}}",
                "id": "{{BindingPack.Id}}:walk-on-w",
                "action": "{{BindingPack.Id}}:walk",
                "device": "keyboard",
                "input": "W",
                "modifiers": ["ctrl"]
              }
            ]
            """);

        var load = pack.LoadInto(new InputBindings());

        var fault = TheOneFault(load);
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Checks));
            Assert.That(fault.Where.Pack, Is.EqualTo(BindingPack.Id));
            Assert.That(fault.Where.Line, Is.EqualTo(ModifiersLine));
            Assert.That(fault.Message, Does.Contain("'ctrl'").And.Contain("control"));
        });
    }

    [Test]
    public void Load_ABindingTheCheckRefused_LeavesNoBindingLoadedAtAll()
    {
        var bindings = new InputBindings();
        using var pack = BindingPack.Holding($"[{Def("keyboard", "Wwww", $"{BindingPack.Id}:walk")}]");

        pack.LoadInto(bindings);

        Assert.That(bindings.ActionCount, Is.Zero);
    }

    [Test]
    public void Load_ADefOfSomeOtherTypeBesideABinding_IsNoBindingAndNoFault()
    {
        var bindings = new InputBindings();
        using var pack = BindingPack.Holding(
            $$"""
              [
                {{Def("keyboard", "W", $"{BindingPack.Id}:walk")}},
                { "type": "{{BindingPack.OtherType}}", "id": "{{BindingPack.Id}}:a-thing", "count": 3 }
              ]
              """);

        var load = pack.LoadInto(bindings);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Is.Empty);
            Assert.That(bindings.ActionCount, Is.EqualTo(1));
            Assert.That(bindings.ActionAt(0).ToString(), Is.EqualTo($"{BindingPack.Id}:walk"));
        });
    }

    private static ContentLoad Loading(string device, string input, string? action = null)
    {
        using var pack = BindingPack.Holding($$"""
            [
              {
                "type": "{{InputBindings.DefType}}",
                "id": "{{BindingPack.Id}}:walk-on-w",
                "action": "{{action ?? $"{BindingPack.Id}:walk"}}",
                "device": "{{device}}",
                "input": "{{input}}"
              }
            ]
            """);
        return pack.LoadInto(new InputBindings());
    }

    private static string Def(string device, string input, string action) =>
        $$"""
          {
            "type": "{{InputBindings.DefType}}",
            "id": "{{BindingPack.Id}}:walk-on-w",
            "action": "{{action}}",
            "device": "{{device}}",
            "input": "{{input}}"
          }
          """;

    private static ContentError TheOneFault(ContentLoad load)
    {
        Assert.That(load.Errors, Has.Length.EqualTo(1), string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return load.Errors[0];
    }
}
