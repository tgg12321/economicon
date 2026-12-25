// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// What the engine, a game and a mod declare their player settings as, and what the registry refuses: a
/// second declaration of one ID, and a set that names nothing, names the wrong kind of value or leaves the
/// range the declaration gave (work/window-settings/plan.json, T1).
/// </summary>
internal sealed class PlayerSettingsTests
{
    private static readonly NamespacedId Scale = new("engine:interface-scale");
    private static readonly NamespacedId WindowMode = new("engine:window-mode");
    private static readonly ImmutableArray<string> WindowModes = ["windowed", "borderless", "maximized"];

    private PlayerSettings _settings = null!;

    [SetUp]
    public void SetUp() => _settings = new PlayerSettings();

    [Test]
    public void DeclareWhole_AnIdARangeAndADefault_ReadsBackWhatWasDeclared()
    {
        var scale = _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);

        Assert.Multiple(() =>
        {
            Assert.That(scale.Id, Is.EqualTo(Scale));
            Assert.That(scale.Minimum, Is.EqualTo(100));
            Assert.That(scale.Maximum, Is.EqualTo(200));
            Assert.That(scale.Default, Is.EqualTo(125));
            Assert.That(scale.Value, Is.EqualTo(125), "a setting nobody changed stands at its default");
        });
    }

    [Test]
    public void DeclareChoice_ItsOptionsAndADefault_ReadsBackWhatWasDeclared()
    {
        var mode = _settings.DeclareChoice(WindowMode, WindowModes, @default: "borderless");

        Assert.Multiple(() =>
        {
            Assert.That(mode.Id, Is.EqualTo(WindowMode));
            Assert.That(mode.Options, Is.EqualTo(WindowModes));
            Assert.That(mode.Default, Is.EqualTo("borderless"));
            Assert.That(mode.Chosen, Is.EqualTo("borderless"));
        });
    }

    [Test]
    public void DeclareWhole_AnIdAlreadyDeclared_RefusesNamingTheSetting()
    {
        _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);

        var refusal = Assert.Throws<ArgumentException>(
            () => _settings.DeclareWhole(Scale, minimum: 1, maximum: 2, @default: 1));

        Assert.That(refusal!.Message, Does.Contain("engine:interface-scale"));
    }

    [Test]
    public void DeclareChoice_AnIdAlreadyDeclaredAsAWholeNumber_RefusesNamingTheSetting()
    {
        _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);

        var refusal = Assert.Throws<ArgumentException>(
            () => _settings.DeclareChoice(Scale, WindowModes, @default: "windowed"));

        Assert.That(refusal!.Message, Does.Contain("engine:interface-scale"));
    }

    [Test]
    public void DeclareWhole_ADefaultOutsideTheRange_RefusesNamingTheSettingAndTheRange()
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 400));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("engine:interface-scale"));
            Assert.That(refusal.Message, Does.Contain("400"));
            Assert.That(refusal.Message, Does.Contain("200"));
        });
    }

    [Test]
    public void DeclareWhole_AMaximumBelowTheMinimum_Refuses()
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => _settings.DeclareWhole(Scale, minimum: 200, maximum: 100, @default: 150));

        Assert.That(refusal!.Message, Does.Contain("engine:interface-scale"));
    }

    [Test]
    public void DeclareChoice_ADefaultThatIsNotAnOption_RefusesNamingTheSettingAndTheDefault()
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => _settings.DeclareChoice(WindowMode, WindowModes, @default: "exclusive"));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("engine:window-mode"));
            Assert.That(refusal.Message, Does.Contain("exclusive"));
        });
    }

    [Test]
    public void DeclareChoice_NoOptions_RefusesNamingTheSetting()
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => _settings.DeclareChoice(WindowMode, [], @default: "windowed"));

        Assert.That(refusal!.Message, Does.Contain("engine:window-mode"));
    }

    [Test]
    public void SetWhole_AValueInTheRange_ReachesTheSettingTheDeclarerHolds()
    {
        var scale = _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);

        _settings.SetWhole(Scale, 150);

        Assert.That(scale.Value, Is.EqualTo(150), "whoever reads the setting sees the change without a restart");
    }

    [Test]
    public void SetChoice_AnOptionThatWasDeclared_ReachesTheSettingTheDeclarerHolds()
    {
        var mode = _settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed");

        _settings.SetChoice(WindowMode, "maximized");

        Assert.That(mode.Chosen, Is.EqualTo("maximized"));
    }

    [Test]
    public void SetWhole_AnIdNobodyDeclared_RefusesNamingTheSetting()
    {
        var refusal = Assert.Throws<ArgumentException>(() => _settings.SetWhole(Scale, 150));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("engine:interface-scale"));
            Assert.That(refusal.Message, Does.Contain("declared"));
        });
    }

    [Test]
    public void SetChoice_AnIdNobodyDeclared_RefusesNamingTheSetting()
    {
        var refusal = Assert.Throws<ArgumentException>(() => _settings.SetChoice(WindowMode, "windowed"));

        Assert.That(refusal!.Message, Does.Contain("engine:window-mode"));
    }

    [Test]
    public void SetWhole_ASettingDeclaredAsAChoice_RefusesSayingWhatItIs()
    {
        _settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed");

        var refusal = Assert.Throws<ArgumentException>(() => _settings.SetWhole(WindowMode, 1));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("engine:window-mode"));
            Assert.That(refusal.Message, Does.Contain("choice"));
        });
    }

    [Test]
    public void SetChoice_ASettingDeclaredAsAWholeNumber_RefusesSayingWhatItIs()
    {
        _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);

        var refusal = Assert.Throws<ArgumentException>(() => _settings.SetChoice(Scale, "windowed"));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("engine:interface-scale"));
            Assert.That(refusal.Message, Does.Contain("whole number"));
        });
    }

    [TestCase(99L, TestName = "SetWhole_BelowTheMinimum_RefusesNamingTheSettingAndTheRange")]
    [TestCase(201L, TestName = "SetWhole_AboveTheMaximum_RefusesNamingTheSettingAndTheRange")]
    public void SetWhole_OutsideTheRange_RefusesNamingTheSettingAndTheRange(long value)
    {
        var scale = _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);

        var refusal = Assert.Throws<ArgumentException>(() => _settings.SetWhole(Scale, value));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("engine:interface-scale"));
            Assert.That(refusal.Message, Does.Contain("100"));
            Assert.That(refusal.Message, Does.Contain("200"));
            Assert.That(scale.Value, Is.EqualTo(125), "a refused set changes nothing");
        });
    }

    [Test]
    public void SetChoice_AnOptionThatWasNotDeclared_RefusesNamingTheSettingAndTheOptions()
    {
        var mode = _settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed");

        var refusal = Assert.Throws<ArgumentException>(() => _settings.SetChoice(WindowMode, "exclusive"));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("engine:window-mode"));
            Assert.That(refusal.Message, Does.Contain("exclusive"));
            Assert.That(refusal.Message, Does.Contain("borderless"), "the message says what it could be");
            Assert.That(mode.Chosen, Is.EqualTo("windowed"), "a refused set changes nothing");
        });
    }

    [Test]
    public void Declare_SettingsOfBothKinds_KeepsEachOnesOwnValue()
    {
        var scale = _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);
        var mode = _settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed");

        _settings.SetWhole(Scale, 175);
        _settings.SetChoice(WindowMode, "borderless");

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(175));
            Assert.That(mode.Chosen, Is.EqualTo("borderless"));
        });
    }

    [Test]
    public void SetWhole_ASettingDeclaredToTakeEffectAtTheNextStart_SaysTheNextStartIsWhenItWill()
    {
        _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125, SettingEffect.AtTheNextStart);

        var effect = _settings.SetWhole(Scale, 175);

        Assert.That(effect, Is.EqualTo(SettingEffect.AtTheNextStart));
    }

    [Test]
    public void SetChoice_ASettingDeclaredToTakeEffectAtOnce_SaysItHasTakenEffect()
    {
        _settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed", SettingEffect.AtOnce);

        var effect = _settings.SetChoice(WindowMode, "borderless");

        Assert.That(effect, Is.EqualTo(SettingEffect.AtOnce));
    }

    [Test]
    public void Declare_WithNoEffectGiven_TakesEffectAtOnce()
    {
        var scale = _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);
        var mode = _settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed");

        Assert.Multiple(() =>
        {
            Assert.That(scale.Effect, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(mode.Effect, Is.EqualTo(SettingEffect.AtOnce));
        });
    }

    [Test]
    public void Declare_ASettingThatWaitsForTheNextStart_SaysSoBeforeAnybodySetsIt()
    {
        var scale = _settings.DeclareWhole(
            Scale, minimum: 100, maximum: 200, @default: 125, SettingEffect.AtTheNextStart);

        Assert.That(scale.Effect, Is.EqualTo(SettingEffect.AtTheNextStart));
    }

    [Test]
    public void Reset_ASettingThePlayerChanged_PutsItBackToItsDefaultAndSaysWhenThatReachesTheReader()
    {
        var scale = _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);
        var mode = _settings.DeclareChoice(
            WindowMode, WindowModes, @default: "windowed", SettingEffect.AtTheNextStart);
        _settings.SetWhole(Scale, 175);
        _settings.SetChoice(WindowMode, "maximized");

        var whole = _settings.Reset(Scale);
        var choice = _settings.Reset(WindowMode);

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(125));
            Assert.That(mode.Chosen, Is.EqualTo("windowed"));
            Assert.That(whole, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(choice, Is.EqualTo(SettingEffect.AtTheNextStart));
        });
    }

    [Test]
    public void Reset_AnIdNobodyDeclared_RefusesNamingTheSetting()
    {
        var refusal = Assert.Throws<ArgumentException>(() => _settings.Reset(Scale));

        Assert.That(refusal!.Message, Does.Contain(Scale.ToString()));
    }

    [Test]
    public void List_SettingsDeclaredInAnyOrder_GivesEveryOneSortedByIdWithWhatItWasDeclaredAs()
    {
        _settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed", SettingEffect.AtTheNextStart);
        _settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);
        _settings.SetChoice(WindowMode, "maximized");

        var listed = _settings.List();

        Assert.Multiple(() =>
        {
            Assert.That(
                listed.Select(setting => setting.Id),
                Is.EqualTo(new[] { Scale, WindowMode }),
                "sorted by ID, not in the order the packs happened to declare them");
            Assert.That(listed[0].Kind, Is.EqualTo(SettingKind.Whole));
            Assert.That(listed[0].Value, Is.EqualTo(125));
            Assert.That(listed[0].Default, Is.EqualTo(125));
            Assert.That(listed[0].Minimum, Is.EqualTo(100));
            Assert.That(listed[0].Maximum, Is.EqualTo(200));
            Assert.That(listed[0].Options, Is.Empty);
            Assert.That(listed[0].ChosenOption, Is.Null, "a whole setting stands at no option");
            Assert.That(listed[0].Effect, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(listed[1].Kind, Is.EqualTo(SettingKind.Choice));
            Assert.That(listed[1].Options, Is.EqualTo(WindowModes));
            Assert.That(listed[1].ChosenOption, Is.EqualTo("maximized"));
            Assert.That(listed[1].DefaultOption, Is.EqualTo("windowed"));
            Assert.That(listed[1].Effect, Is.EqualTo(SettingEffect.AtTheNextStart));
        });
    }
}
