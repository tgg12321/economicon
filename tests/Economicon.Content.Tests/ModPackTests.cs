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

    // Three mods that differ in one thing only: how each writes its dependency on the base pack. The first
    // asks for versions of it that include the one the base pack is at, the second for versions that exclude
    // it, the third names it by ID alone as a pack did before a range could be written.
    private const string AsksForVersionsId = "testpack.asks-for-versions";

    private const string AsksForALaterBaseId = "testpack.asks-for-a-later-base";

    private const string AsksForAnyVersionId = "testpack.asks-for-any-version";

    // What those mods write and what the base pack declares, so a fault's message is read against the text a
    // modder wrote rather than against a sentence this test made up.
    private const string TheBasePacksVersion = "1.0.0";

    private const string TheVersionsTheLateModNeeds = "[2.0.0,)";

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

    private static readonly string[] BaseThenTheModAskingForVersions = [BaseId, AsksForVersionsId];

    private static readonly string[] BaseThenTheModAskingForAnyVersion = [BaseId, AsksForAnyVersionId];

    private static readonly string[] BothPacksTheVersionFaultIsAbout = [AsksForALaterBaseId, BaseId];

    private static readonly string[] OnlyTheBasePack = [BaseId];

    private static readonly string[] WhatTheCodePackHolds = [CodeFile, ModOnly, PackManifest.FileName];

    // What a game hands over, and all of it: where each pack is, which game is running, the order the player
    // chose and the limits. Nothing here says which pack is the base game's.
    private static readonly string[] WhatTheLoadingCallTakes = ["sources", "game", "playerOrder", "limits"];

    private static string PacksRoot => Path.Combine(AppContext.BaseDirectory, "testpacks");

    private static string BasePack => Path.Combine(PacksRoot, "testpack-base-game");

    private static string ModSortingFirst => Path.Combine(PacksRoot, "testpack-mod-sorting-first");

    private static string ModSortingLast => Path.Combine(PacksRoot, "testpack-mod-sorting-last");

    private static string ModAskingForVersions => Path.Combine(PacksRoot, "testpack-mod-with-a-range-that-fits");

    private static string ModAskingForALaterBase => Path.Combine(PacksRoot, "testpack-mod-with-a-range-that-misses");

    private static string ModAskingForAnyVersion => Path.Combine(PacksRoot, "testpack-mod-with-no-range");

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
        using var packs = PackSet.Open([BasePack, ModSortingFirst, ModSortingLast]);

        var code = packs.Lookup.Find(CodeFile).File!.Value;
        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));

            // An assembly loaded out of a pack would stand in the test host under the name of the file it
            // came from, and nothing of these packs does: the load listed the pack's files and loaded none.
            Assert.That(LoadedAssemblyNames(), Has.None.Contains(TestPacksAreNamed));

            // Nor could one: the file this pack calls an assembly holds text rather than a program image,
            // and the pack loads all the same. Handing over its bytes is everything the engine does with it.
            Assert.That(Text(code), Does.StartWith("not an assembly"));
        });
    }

    [Test]
    public void Open_TheOneCallThatLoadsThem_TakesNoArgumentThatNamesTheBasePack()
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

    [Test]
    public void Open_AModAskingForVersionsOfTheBasePackThatIncludeTheOneItIsAt_LoadsItAfterTheBasePack()
    {
        using var packs = PackSet.Open([ModAskingForVersions, BasePack]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(Ids(packs), Is.EqualTo(BaseThenTheModAskingForVersions));
            Assert.That(packs.Packs[1].Reason, Is.EqualTo(PackOrderReason.FollowsDependency));
            Assert.That(packs.Packs[1].Follows, Is.EqualTo(BaseId));
        });
    }

    [Test]
    public void Open_AModAskingForVersionsOfTheBasePackThatExcludeTheOneItIsAt_NamesBothPacksAndBothVersions()
    {
        using var packs = PackSet.Open([ModAskingForALaterBase, BasePack]);

        var fault = packs.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.DependencyVersionMismatch));
            Assert.That(fault.Ids, Is.EqualTo(BothPacksTheVersionFaultIsAbout));
            Assert.That(fault.Where.Pack, Is.EqualTo(AsksForALaterBaseId));
            Assert.That(fault.Where.Path, Is.EqualTo(PackManifest.FileName));
            Assert.That(fault.Where.Line, Is.GreaterThan(0));
            Assert.That(fault.Message, Does.Contain(TheVersionsTheLateModNeeds));
            Assert.That(fault.Message, Does.Contain(TheBasePacksVersion));

            // A pack set with an ordering fault has no load order, so neither pack loads.
            Assert.That(packs.Ok, Is.False);
            Assert.That(packs.Packs, Is.Empty);
        });
    }

    [Test]
    public void Open_AModNamingTheBasePackByIdAlone_LoadsItAfterTheBasePackAsItAlwaysHas()
    {
        using var packs = PackSet.Open([ModAskingForAnyVersion, BasePack]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(Ids(packs), Is.EqualTo(BaseThenTheModAskingForAnyVersion));
            Assert.That(packs.Packs[1].Reason, Is.EqualTo(PackOrderReason.FollowsDependency));
            Assert.That(packs.Packs[1].Follows, Is.EqualTo(BaseId));

            // The entry carries no range at all, which is what makes it mean any version of that pack.
            Assert.That(packs.Packs[1].Manifest.Dependencies.Single().Versions, Is.Null);
        });
    }

    private static string[] Ids(PackSet packs) => [.. packs.Packs.Select(pack => pack.Manifest.Id)];

    private static string Text(PackFile file) => Encoding.UTF8.GetString(file.Read().Bytes.Span);

    // Every assembly the test host holds, by name rather than by file, because the file an assembly came
    // from is not readable in a single-file build and its name is what a pack's code would arrive under.
    private static string[] LoadedAssemblyNames() =>
        [.. AppDomain.CurrentDomain.GetAssemblies().Select(each => each.GetName().Name!).Order(StringComparer.Ordinal)];

    private static string Faults(PackSet packs) => string.Join("; ", packs.Errors.Select(fault => fault.ToString()));
}
