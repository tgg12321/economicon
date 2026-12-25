// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Economicon.Content;
using Economicon.Content.Tests;
using NUnit.Framework;
using static Economicon.Mods.Tests.StandInPacks;

namespace Economicon.Mods.Tests;

/// <summary>
/// Every way the loader refuses a pack's code, in one place. A code fault is a content fault: same kind, same
/// stage, same place (pack, file, and a line where there is one), so a host and <c>econ</c> report a mod that
/// will not load beside a mod whose data will not read, through one shape and one list.
/// </summary>
[TestFixture]
public sealed partial class LoaderRefusalsTests
{
    [TestCaseSource(nameof(TheRefusalsOfTheLoader))]
    public void EveryRefusalOfTheLoader_NamesItsKindThePackAndTheFile(
        ContentErrorKind kind,
        Func<ContentError> refuse)
    {
        var fault = refuse();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(kind));
            Assert.That(ContentError.NameOf(fault.Kind), Is.Not.EqualTo("unknown"));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Reading));
            Assert.That(fault.Where.Pack, Is.Not.Empty, "a code fault names the pack it is about");
            Assert.That(fault.Where.Path, Is.Not.Empty, "a code fault names the file it is about");
            Assert.That(fault.Where.Line, Is.Zero, "a built file has no line to name");
            Assert.That(fault.Message, Is.Not.Empty);
        });
    }

    // The guard on the list above: a refusal the loader gains without a scenario here would be a second shape
    // nobody checked, so the loader's own source is read for the kinds it names and each has to be covered.
    [Test]
    public void TheLoadersSource_NamesNoRefusalKindWithoutAScenarioHere()
    {
        var covered = TheRefusalsOfTheLoader().Select(refusal => (ContentErrorKind)refusal.Arguments[0]!);

        var named = KindsNamedInTheLoader();

        Assert.That(named, Is.Not.Empty, "the loader's source should name the kinds it refuses with");
        Assert.That(named, Is.SubsetOf(covered));
    }

    private static IEnumerable<TestCaseData> TheRefusalsOfTheLoader()
    {
        yield return Refusal(
            ContentErrorKind.HostLoadsNoCode,
            folder => new PackCode(PackCarrying(folder, "testmod", Lockstep), dynamicCodeSupported: false)
                .Load(FileOf(Lockstep)).Error!);

        yield return Refusal(
            ContentErrorKind.PathNotInsidePack,
            folder => CodeIn(folder, "testmod", Lockstep).Load("../elsewhere.dll").Error!);

        yield return Refusal(
            ContentErrorKind.FileNotInPack,
            folder => CodeIn(folder, "testmod", Lockstep).Load("code/NotHere.dll").Error!);

        yield return Refusal(
            ContentErrorKind.FileIsNotAnAssembly,
            folder => CodeIn(folder, "testmod", Lockstep, NotAnAssembly).Load(FileOf(Lockstep)).Error!);

        yield return Refusal(
            ContentErrorKind.AssemblyNotStampedWithTier,
            folder => TheRefusalOf(CodePackAt(folder, "testpresentation", Presentation)));

        yield return Refusal(
            ContentErrorKind.AssemblyDeclaresNoModule,
            folder => TheRefusalOf(CodePackAt(folder, "testnodeclaration", NoDeclaration)));

        yield return Refusal(
            ContentErrorKind.DeclaredModuleUnusable,
            folder => TheRefusalOf(CodePackAt(folder, "testbaddeclaration", BadDeclaration)));

        yield return Refusal(
            ContentErrorKind.CodeFromAnUndeclaredPack,
            folder => TheRefusalOf(
                CodePackAt(folder, "testshelf", Shelf),
                CodePackAt(folder, "testwideshelf", WideShelf)));

        yield return Refusal(
            ContentErrorKind.DuplicateModuleId,
            folder => TheRefusalOf(
                CodePackAt(folder, "testmod", Lockstep),
                CodePackAt(folder, "other", Lockstep, dependencies: "testmod")));

        yield return Refusal(
            ContentErrorKind.ModuleIdOutsideItsPack,
            folder => TheRefusalOf(CodePackAt(folder, "elsewhere", Lockstep)));

        yield return Refusal(
            ContentErrorKind.ModuleThrewWhenMade,
            folder => TheRefusalOf(CodePackAt(folder, "testthrows", ThrowsWhenMade)));

        yield return Refusal(
            ContentErrorKind.CodeNeedsAMissingMember,
            folder => TheRefusalOf(TheWithdrawnMembersPack(folder)));

        yield return Refusal(
            ContentErrorKind.AssemblyDeclaresNoScreens,
            folder => TheScreensRefusalOf(
                CodePackAt(folder, "testnodeclaration", [(NoDeclaration, PackAssemblyRuns.Presentation)])));

        yield return Refusal(
            ContentErrorKind.DeclaredScreensUnusable,
            folder => TheScreensRefusalOf(
                CodePackAt(folder, "testbadscreens", [(BadScreens, PackAssemblyRuns.Presentation)])));

        yield return Refusal(
            ContentErrorKind.ScreensThrewWhenMade,
            folder => TheScreensRefusalOf(
                CodePackAt(folder, "testscreensthrow", [(ScreensThatThrow, PackAssemblyRuns.Presentation)])));

        yield return Refusal(
            ContentErrorKind.ScreensIdOutsideItsPack,
            folder => TheScreensRefusalOf(
                CodePackAt(folder, "elsewhere", [(Presentation, PackAssemblyRuns.Presentation)])));
    }

    // Each refusal is staged in a pack folder of its own, which is gone by the time the fault is read: a
    // fault a host reports says where the pack was, and never needs the pack still to be there.
    private static TestCaseData Refusal(ContentErrorKind kind, Func<TestFolder, ContentError> refuse)
    {
        ContentError Staged()
        {
            using var folder = TestFolder.Create();
            return refuse(folder);
        }

        return new TestCaseData(kind, (Func<ContentError>)Staged).SetName($"{{m}}({ContentError.NameOf(kind)})");
    }

    // The first fault a run of these packs reaches, whether the load refused the file or making the modules
    // refused what it declared: both are the loader saying a pack's code cannot be part of a world.
    private static ContentError TheRefusalOf(params string[] packs)
    {
        using var set = PackSet.Open([.. packs]);
        var code = LoadedCode.Of(set);
        if (!code.Ok)
        {
            return code.Errors[0];
        }

        var modules = PackModules.Of(code);
        Assert.That(modules.Ok, Is.False, "the loader should have refused these packs");
        return modules.Errors[0];
    }

    // The same, for the presentation half: the first fault a host that draws reaches in these packs, whether
    // the load refused the file or making the screens refused what it declared.
    private static ContentError TheScreensRefusalOf(params string[] packs)
    {
        using var set = PackSet.Open([.. packs]);
        var code = LoadedCode.Of(set, draws: true);
        if (!code.Ok)
        {
            return code.Errors[0];
        }

        var screens = PackScreens.Of(code);
        Assert.That(screens.Ok, Is.False, "the loader should have refused these packs");
        return screens.Errors[0];
    }

    // A pack shipping the second build of the stand-in library, with a mod built against a member only the
    // first build has: the run hands the code a library without the member it asks for.
    private static string TheWithdrawnMembersPack(TestFolder folder)
    {
        var pack = CodePackAt(folder, "testwithdrawn", NeedsWithdrawn);
        LibraryInPackAt(folder, "testwithdrawn", "two");
        return pack;
    }

    private static PackCode CodeIn(TestFolder folder, string id, string mod, byte[]? instead = null)
    {
        var pack = PackCarrying(folder, id, mod);
        if (instead is not null)
        {
            folder.WriteBytes($"{id}/{FileOf(mod)}", instead);
        }

        return new PackCode(pack);
    }

    private static ContentPack PackCarrying(TestFolder folder, string id, string mod)
    {
        var opened = FolderPack.Open(id, CodePackAt(folder, id, mod));
        Assert.That(opened.Error, Is.Null, "the pack holding a stand-in mod should open");
        return opened.Pack!;
    }

    private static byte[] NotAnAssembly => "the source, under the build's name"u8.ToArray();

    // Every refusal kind the loader's own source names, which is the list this fixture has to cover. The
    // kinds it passes on from reading a pack's files are covered here too and are named in no loader source.
    private static IEnumerable<ContentErrorKind> KindsNamedInTheLoader() =>
        Directory.EnumerateFiles(Path.Combine(WorktreeRoot(), "src", "Economicon.Mods"), "*.cs")
            .SelectMany(source => NamedKind().Matches(File.ReadAllText(source)))
            .Select(match => Enum.Parse<ContentErrorKind>(match.Groups["kind"].Value))
            .Distinct();

    private static string WorktreeRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Economicon.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
               ?? throw new InvalidOperationException("The solution's own folder is not above the build output.");
    }

    [GeneratedRegex(@"ContentErrorKind\.(?<kind>[A-Za-z][A-Za-z0-9]*)", RegexOptions.None, 1000)]
    private static partial Regex NamedKind();
}
