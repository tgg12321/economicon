// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The moddability proof (design principle 3): three packs committed under <c>testmods/packs</c>, with no
/// game meaning, loaded through <see cref="PackSet.Open"/> and nothing else - no internal helper, no
/// <c>InternalsVisibleTo</c>, no second entry point for the base game. The pack standing in for the base
/// game is one of the sources like any other, and each pack sits in a folder named nothing like the ID it
/// declares, so what these tests see is what a modder's own pack would get.
/// </summary>
public class ModPackTests
{
    private const string BaseId = "testpack.base";

    // Sorts before the base pack's ID ('a' < 'b') and depends on it, so the dependency and the ID tie-break
    // disagree about where it goes.
    private const string SortsFirstId = "testpack.a-mod";

    // Sorts after the base pack's ID, depends on it, and is the pack that says it carries code.
    private const string SortsLastId = "testpack.z-mod";

    private const string Shared = "data/shared.json";
    private const string BaseOnly = "data/base-only.json";
    private const string ModOnly = "data/late-only.json";
    private const string CodeFile = "code/testpack.z-mod.dll";

    // What every test pack's ID and every file it carries code in begins with.
    private const string TestPacksAreNamed = "testpack";

    private static readonly string[] BaseThenTheModSortingFirst = [BaseId, SortsFirstId];

    private static readonly string[] BaseThenTheModSortingLast = [BaseId, SortsLastId];

    private static readonly string[] TheIdOrder = [BaseId, SortsFirstId, SortsLastId];

    private static readonly string[] TheOrderThePlayerChose = [BaseId, SortsLastId, SortsFirstId];

    private static readonly string[] OnlyTheBasePack = [BaseId];

    private static readonly string[] WhatTheCodePackHolds = [CodeFile, ModOnly, PackManifest.FileName];

    // What a game hands over, and all of it: where each pack is, which game is running, the order the player
    // chose and the limits. Nothing here says which pack is the base game's.
    private static readonly string[] WhatTheLoadingCallTakes = ["sources", "game", "playerOrder", "limits"];

    private static string PacksRoot => Path.Combine(AppContext.BaseDirectory, "testpacks");

    private static string BasePack => Path.Combine(PacksRoot, "testpack-base-game");

    private static string ModSortingFirst => Path.Combine(PacksRoot, "testpack-mod-sorting-first");

    private static string ModSortingLast => Path.Combine(PacksRoot, "testpack-mod-sorting-last");

    [Test]
    public void Open_AModWhoseIdSortsBeforeTheBasePacks_LoadsItAfterTheBasePack()
    {
        using var packs = PackSet.Open([ModSortingFirst, BasePack]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(Ids(packs), Is.EqualTo(BaseThenTheModSortingFirst));
            Assert.That(packs.Packs[1].Reason, Is.EqualTo(PackOrderReason.FollowsDependency));
            Assert.That(packs.Packs[1].Follows, Is.EqualTo(BaseId));
        });
    }

    [Test]
    public void Open_AModWhoseIdSortsAfterTheBasePacks_LoadsItAfterTheBasePack()
    {
        using var packs = PackSet.Open([ModSortingLast, BasePack]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(Ids(packs), Is.EqualTo(BaseThenTheModSortingLast));
            Assert.That(packs.Packs[1].Reason, Is.EqualTo(PackOrderReason.FollowsDependency));
            Assert.That(packs.Packs[1].Follows, Is.EqualTo(BaseId));
        });
    }

    [Test]
    public void Open_ThePlayerChoseAnOrderTheIdsDoNotGive_LoadsThePacksInTheOrderHeChose()
    {
        using var byId = PackSet.Open([BasePack, ModSortingFirst, ModSortingLast]);
        using var asChosen = PackSet.Open(
            [BasePack, ModSortingFirst, ModSortingLast], playerOrder: [.. TheOrderThePlayerChose]);

        Assert.Multiple(() =>
        {
            Assert.That(asChosen.Ok, Is.True, Faults(asChosen));
            Assert.That(Ids(byId), Is.EqualTo(TheIdOrder), "the order the IDs give, which the player's differs from");
            Assert.That(Ids(asChosen), Is.EqualTo(TheOrderThePlayerChose));
            Assert.That(
                asChosen.Packs.Select(pack => pack.Reason),
                Is.All.EqualTo(PackOrderReason.PlayerOrder));
        });
    }

    [Test]
    public void Open_APathTheBasePackAndAModBothHold_FindsTheModsAndSaysWhatItOverrides()
    {
        using var packs = PackSet.Open([BasePack, ModSortingFirst]);

        var shared = packs.Lookup.Find(Shared);
        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(shared.File!.Value.Pack.Pack, Is.EqualTo(SortsFirstId));
            Assert.That(shared.Overrides, Is.EqualTo(OnlyTheBasePack));
            Assert.That(Text(shared.File!.Value), Does.Contain(SortsFirstId));

            // The base pack's own file is still there: a later pack replaces the path it holds, not the pack.
            Assert.That(packs.Lookup.Find(BaseOnly).File!.Value.Pack.Pack, Is.EqualTo(BaseId));
        });
    }

    [Test]
    public void Open_APackThatSaysItCarriesCode_LoadsItsFilesAndIsListedAsCarryingCode()
    {
        using var packs = PackSet.Open([BasePack, ModSortingFirst, ModSortingLast]);

        var codePack = packs.Packs.Single(pack => string.Equals(pack.Manifest.Id, SortsLastId, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(codePack.Manifest.CarriesCode, Is.True);
            Assert.That(
                packs.Packs.Where(pack => !string.Equals(pack.Manifest.Id, SortsLastId, StringComparison.Ordinal))
                    .Select(pack => pack.Manifest.CarriesCode),
                Is.All.False);
            Assert.That(
                packs.Lookup.Files.Where(file => string.Equals(file.Pack.Pack, SortsLastId, StringComparison.Ordinal))
                    .Select(file => file.Path),
                Is.EqualTo(WhatTheCodePackHolds));
            Assert.That(packs.Lookup.Find(ModOnly).File!.Value.Pack.Pack, Is.EqualTo(SortsLastId));
        });
    }

    [Test]
    public void Open_APackThatSaysItCarriesCode_LoadsNoAssemblyFromIt()
    {
        // Everything a load touches is loaded before the assemblies are counted, so the count below is the
        // loading itself and not the first use of a type in this test.
        _ = typeof(PackSet).Assembly;
        PackSet.Open([]).Dispose();
        var before = LoadedAssemblies();

        using var packs = PackSet.Open([BasePack, ModSortingFirst, ModSortingLast]);
        var after = LoadedAssemblies();

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(after, Is.EqualTo(before), "loading the packs loaded an assembly");
            Assert.That(after, Has.None.Contains(TestPacksAreNamed));

            // The file the pack calls an assembly is not one, and the engine still loads the pack: all it
            // ever does with that file is hand over its bytes, and a loader would have refused them.
            Assert.That(Text(packs.Lookup.Find(CodeFile).File!.Value), Does.StartWith("not an assembly"));
        });
    }

    [Test]
    public void Open_TheBasePackAndTwoMods_TakesNoArgumentThatNamesTheBasePack()
    {
        var takes = typeof(PackSet).GetMethod(nameof(PackSet.Open), BindingFlags.Public | BindingFlags.Static)!;

        Assert.That(takes.GetParameters().Select(each => each.Name), Is.EqualTo(WhatTheLoadingCallTakes));
    }

    [Test]
    public void Open_TheSamePacksInAnotherSourceOrder_GivesTheSameLoadOrder()
    {
        using var oneWay = PackSet.Open([BasePack, ModSortingFirst, ModSortingLast]);
        using var theOther = PackSet.Open([ModSortingLast, ModSortingFirst, BasePack]);

        Assert.Multiple(() =>
        {
            Assert.That(oneWay.Ok, Is.True, Faults(oneWay));
            Assert.That(Ids(theOther), Is.EqualTo(Ids(oneWay)));
            Assert.That(
                theOther.Lookup.Files.Select(file => file.Pack.Pack + "/" + file.Path),
                Is.EqualTo(oneWay.Lookup.Files.Select(file => file.Pack.Pack + "/" + file.Path)));
        });
    }

    private static string[] Ids(PackSet packs) => [.. packs.Packs.Select(pack => pack.Manifest.Id)];

    private static string Text(PackFile file) => Encoding.UTF8.GetString(file.Read().Bytes.Span);

    // Every assembly the test host holds, by identity rather than by file: an assembly loaded from a pack
    // would be one more of these, and it could only be named after the pack's own file.
    private static string[] LoadedAssemblies() =>
        [.. AppDomain.CurrentDomain.GetAssemblies().Select(each => each.FullName!).Order(StringComparer.Ordinal)];

    private static string Faults(PackSet packs) => string.Join("; ", packs.Errors.Select(fault => fault.ToString()));
}
