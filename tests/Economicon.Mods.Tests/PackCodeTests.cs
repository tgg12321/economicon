// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Mods.Tests;

/// <summary>
/// Loading the code a pack carries. The assembly these tests load is the stand-in mod, built by the solution
/// and copied into a pack folder, never referenced: nothing here knows one of its types at compile time.
/// </summary>
[TestFixture]
public sealed class PackCodeTests
{
    private const string ModFile = "code/TestMod.dll";
    private const string ModType = "TestMod.WidgetModule";

    /// <summary>The pack folder the build copied the stand-in mod into, beside these tests.</summary>
    private static string StandInPackFolder => Path.Combine(AppContext.BaseDirectory, "standinmodpack");

    private static string StandInModFile => Path.Combine(StandInPackFolder, "code", "TestMod.dll");

    private static ContentPack OpenTheStandInPack() => OpenPackAt(StandInPackFolder);

    private static ContentPack OpenPackAt(string root)
    {
        var opened = FolderPack.Open("standin", root);
        Assert.That(opened.Error, Is.Null, "the pack holding the stand-in mod should open");
        return opened.Pack!;
    }

    [Test]
    public void Load_AssemblyInThePack_GivesBackItsTypes()
    {
        var code = new PackCode(OpenTheStandInPack());

        var loaded = code.Load(ModFile);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Error, Is.Null);
            Assert.That(loaded.Assembly, Is.Not.Null);
            Assert.That(loaded.TypeNamed(ModType), Is.Not.Null);
        });
    }

    [Test]
    public void Load_AssemblyInThePack_KeepsTheBytesItLoadedFrom()
    {
        var code = new PackCode(OpenTheStandInPack());

        var loaded = code.Load(ModFile);

        Assert.That(loaded.Bytes.ToArray(), Is.EqualTo(File.ReadAllBytes(StandInModFile)));
    }

    [Test]
    public void Load_AModBuiltAgainstTheEngine_BindsToTheHostsOwnTypes()
    {
        var code = new PackCode(OpenTheStandInPack());

        var module = code.Load(ModFile).TypeNamed(ModType)!;

        Assert.Multiple(() =>
        {
            Assert.That(
                module.GetInterface(typeof(IModule).FullName!),
                Is.SameAs(typeof(IModule)),
                "the mod's module interface must be the host's own IModule, not a second copy");
            Assert.That(
                module.GetProperty(nameof(IModule.Id))!.PropertyType,
                Is.SameAs(typeof(NamespacedId)),
                "and so must every engine type in its signature");
        });
    }

    [Test]
    public void Load_AnEngineAssemblyBesideTheMod_TakesTheHostsCopyAndNeverOpensThePacks()
    {
        using var folder = TestFolder.Create();
        folder.WriteBytes(ModFile, File.ReadAllBytes(StandInModFile));
        folder.WriteBytes("code/Economicon.Sim.dll", [0x4D, 0x5A, 0x00, 0x00]);

        // Held so no reader could get a byte of it: the host's copy is not merely preferred, the pack's file
        // is never opened at all.
        using var held = new FileStream(
            folder.PathOf("code/Economicon.Sim.dll"),
            FileMode.Open,
            FileAccess.Read,
            FileShare.None);
        var code = new PackCode(OpenPackAt(folder.Path));

        var module = code.Load(ModFile).TypeNamed(ModType)!;

        Assert.That(module.GetInterface(typeof(IModule).FullName!), Is.SameAs(typeof(IModule)));
    }

    [Test]
    public void Load_OnAHostThatLoadsNoCode_RefusesNamingThePackAndTheFile()
    {
        var code = new PackCode(OpenTheStandInPack(), dynamicCodeSupported: false);

        var loaded = code.Load(ModFile);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Assembly, Is.Null);
            Assert.That(loaded.Bytes.IsEmpty, Is.True);
            Assert.That(loaded.Error!.Kind, Is.EqualTo(ContentErrorKind.HostLoadsNoCode));
            Assert.That(loaded.Error.Where.Pack, Is.EqualTo("standin"));
            Assert.That(loaded.Error.Where.Path, Is.EqualTo(ModFile));
            Assert.That(loaded.Error.Message, Does.Contain("native build loads no mod code"));
        });
    }

    [Test]
    public void Load_AFileThatIsNotInThePack_RefusesWithoutLoadingAnything()
    {
        var code = new PackCode(OpenTheStandInPack());

        var loaded = code.Load("code/NotHere.dll");

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Assembly, Is.Null);
            Assert.That(loaded.Error!.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
        });
    }
}
