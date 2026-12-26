// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.UI;
using NUnit.Framework;
using static Economicon.Mods.Tests.StandInPacks;

namespace Economicon.Mods.Tests;

/// <summary>
/// The screens a run's packs bring: what a host that draws resolves out of the presentation assemblies it
/// loaded, which is the first moment a pack's own presentation types are made. A mod reaches the interface
/// this way and through no other, so what cannot be used is refused naming the pack, the file and the reason.
/// </summary>
[TestFixture]
public sealed class PackScreensTests
{
    [Test]
    public void Of_APackWhosePresentationAssemblyDeclaresItsScreens_BringsThemUnderTheirOwnIds()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "testmod", [(Presentation, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        var screens = PackScreens.Of(LoadedCode.Of(packs, draws: true));

        Assert.Multiple(() =>
        {
            Assert.That(screens.Ok, Is.True, Faults(screens));
            Assert.That(
                screens.Screens.Select(brought => brought.Id),
                Is.EqualTo(new NamespacedId[] { new("testmod:floor-screens") }));
        });
    }

    /// <summary>
    /// What the screens a pack brings are for: the view model its layout files bind to, registered under the
    /// mod's own ID through the very call a game makes for its own. Without this a mod's screen could be
    /// written in a pack and bound to nothing.
    /// </summary>
    [Test]
    public void Register_TheScreensAPackBrought_TakesItsViewModelIntoTheGamesOwnRegistry()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "testmod", [(Presentation, PackAssemblyRuns.Presentation)]);
        var views = new ViewModelTypes();

        using var packs = PackSet.Open([only]);
        var screens = PackScreens.Of(LoadedCode.Of(packs, draws: true));
        screens.Screens.Single().Register(views);

        Assert.That(views.Count, Is.EqualTo(1));
    }

    // A presentation assembly a host loaded and found nothing declared in draws nothing: the mod is told so
    // here rather than leaving a player with a pack whose screens never appear.
    [Test]
    public void Of_APresentationAssemblyThatDeclaresNoScreens_RefusesNamingThePackTheFileAndWhatToWrite()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "testmod", [(NoDeclaration, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        var screens = PackScreens.Of(LoadedCode.Of(packs, draws: true));

        Assert.Multiple(() =>
        {
            Assert.That(screens.Ok, Is.False);
            Assert.That(screens.Screens, Is.Empty);
            Assert.That(screens.Errors[0].Kind, Is.EqualTo(ContentErrorKind.AssemblyDeclaresNoScreens));
            Assert.That(screens.Errors[0].Where.Pack, Is.EqualTo("testmod"));
            Assert.That(screens.Errors[0].Where.Path, Is.EqualTo(FileOf(NoDeclaration)));
            Assert.That(screens.Errors[0].Message, Does.Contain("DeclaredScreens"));
        });
    }

    // A type the declaration names that is not screens at all, which the loader says before making anything.
    [Test]
    public void Of_APresentationAssemblyDeclaringATypeThatIsNotScreens_RefusesNamingTheType()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "testbadscreens", [(BadScreens, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        var screens = PackScreens.Of(LoadedCode.Of(packs, draws: true));

        Assert.Multiple(() =>
        {
            Assert.That(screens.Ok, Is.False);
            Assert.That(screens.Screens, Is.Empty);
            Assert.That(screens.Errors[0].Kind, Is.EqualTo(ContentErrorKind.DeclaredScreensUnusable));
            Assert.That(screens.Errors[0].Where.Path, Is.EqualTo(FileOf(BadScreens)));
            Assert.That(screens.Errors[0].Message, Does.Contain("NotTheScreens"));
        });
    }

    // The screens a pack brings name themselves under that pack, as its modules do: an ID under another pack's
    // name would let a mod claim the screens of a pack the player never installed.
    [Test]
    public void Of_ScreensWhoseIdIsNotUnderTheirOwnPack_RefusesNamingBoth()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "someoneelse", [(Presentation, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        var screens = PackScreens.Of(LoadedCode.Of(packs, draws: true));

        Assert.Multiple(() =>
        {
            Assert.That(screens.Ok, Is.False);
            Assert.That(screens.Screens, Is.Empty);
            Assert.That(screens.Errors[0].Kind, Is.EqualTo(ContentErrorKind.ScreensIdOutsideItsPack));
            Assert.That(screens.Errors[0].Message, Does.Contain("testmod:floor-screens"));
            Assert.That(screens.Errors[0].Message, Does.Contain("someoneelse"));
        });
    }

    // A headless run loads no presentation assembly at all, so it resolves no screens and is not at fault for
    // it: nothing about screens makes a run without a window red.
    [Test]
    public void Of_AHeadlessLoadOfThatSamePack_BringsNoScreenAndReportsNoFault()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "testmod", [(Presentation, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        var screens = PackScreens.Of(LoadedCode.Of(packs));

        Assert.Multiple(() =>
        {
            Assert.That(screens.Ok, Is.True, Faults(screens));
            Assert.That(screens.Screens, Is.Empty);
        });
    }

    private static string Faults(PackScreens screens) =>
        string.Join("; ", screens.Errors.Select(fault => fault.ToString()));
}
