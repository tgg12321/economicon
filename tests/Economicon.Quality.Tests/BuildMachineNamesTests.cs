// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The scan a packed build is read by: what it still catches of the machine that packed it, and what it no
/// longer calls a leak. The two shapes it must catch are the ones a real pack leaked before the packing step
/// mapped its paths away - the path of an assembly's own symbol file, and a symbol file's source-link map -
/// and the shape it must not catch is the account name as an ordinary word, which is how a build packed by
/// an account called <c>runner</c> read as leaking twice over.
/// </summary>
public class BuildMachineNamesTests
{
    /// <summary>What a hosted Linux or macOS runner reports as the account that is logged in.</summary>
    private const string AHostedRunner = "runner";

    /// <summary>The library the engine's native library comes out of, as its package records it.</summary>
    private const string ThePackageOfTheNativeLibrary = "ppy.SDL3-CS/2026.1002.1";

    private const string TheNativeLibrary = "SDL3.dll";

    private const string AnEngineAssembly = "Economicon.Core.dll";

    private ScratchFolder _build = null!;

    [SetUp]
    public void MakeABuildFolder()
    {
        _build = ScratchFolder.Create();
        _build.Write("release.json", """{"system":"win-x64"}""");
        _build.Write(
            "IdleGame.Run.deps.json",
            $$"""
            {
              "targets": {
                "net10.0/win-x64": {
                  "{{ThePackageOfTheNativeLibrary}}": {
                    "native": { "runtimes/win-x64/native/{{TheNativeLibrary}}": {} }
                  }
                }
              },
              "libraries": { "{{ThePackageOfTheNativeLibrary}}": { "type": "package" } }
            }
            """);
    }

    [TearDown]
    public void RemoveTheBuildFolder() => _build.Dispose();

    [Test]
    public void NamedUnder_AnAssemblyHoldingThePathOfItsOwnSymbolFile_NamesThatFile()
    {
        _build.Write(
            AnEngineAssembly,
            $@"{Worktree.Root}\src\Economicon.Core\obj\Release\net10.0\Economicon.Core.pdb");

        Assert.That(BuildMachineNames.NamedUnder(_build.Root, AHostedRunner), Does.Contain(
            $"{AnEngineAssembly}: {Worktree.Root}"));
    }

    [Test]
    public void NamedUnder_ASymbolFilesSourceLinkMapOfTheCheckout_NamesThatFile()
    {
        var escaped = Worktree.Root.Replace('/', '\\').Replace("\\", @"\\", StringComparison.Ordinal);
        _build.Write(
            "Economicon.Core.sourcelink.json",
            $$$"""{"documents":{"{{{escaped}}}\\*":"https://raw.githubusercontent.com/x/y/z/*"}}""");

        Assert.That(
            BuildMachineNames.NamedUnder(_build.Root, AHostedRunner),
            Does.Contain($"Economicon.Core.sourcelink.json: {Worktree.Root}"));
    }

    /// <summary>
    /// A path through the home folder of the account that packed, with nothing of the checkout in it: the
    /// package cache the compiler read, which is where an account name leaks on its own.
    /// </summary>
    [Test]
    public void NamedUnder_APathThroughTheHomeFolderOfTheAccountThatPacked_NamesThatFile()
    {
        _build.Write(AnEngineAssembly, $"/home/{AHostedRunner}/.nuget/packages/x/1.0.0/lib/x.pdb");

        Assert.That(BuildMachineNames.NamedUnder(_build.Root, AHostedRunner), Does.Contain(
            $"{AnEngineAssembly}: /{AHostedRunner}/"));
    }

    /// <summary>
    /// The account name as an ordinary word is not a path: the library .NET ships its regular expressions in
    /// holds the field name <c>_runner</c>, and a build packed by an account of that name is not leaking it.
    /// </summary>
    [Test]
    public void NamedUnder_TheAccountNameAsAWordInsideAnAssembly_NamesNothing()
    {
        _build.Write(AnEngineAssembly, $"CompiledRegexRunner\0_{AHostedRunner}\0StackHelper");

        Assert.That(BuildMachineNames.NamedUnder(_build.Root, AHostedRunner), Is.Empty);
    }

    /// <summary>
    /// The publish copies a package's files byte for byte, so a path inside one is the machine that built
    /// that package - SDL3-CS carries the hosted runner that built it - and says nothing about this build.
    /// </summary>
    [Test]
    public void NamedUnder_APathInsideAFileAPackageBrought_NamesNothing()
    {
        _build.Write(TheNativeLibrary, $"/home/{AHostedRunner}/work/SDL3-CS/SDL3-CS/obj/SDL3-CS.pdb");

        Assert.That(BuildMachineNames.NamedUnder(_build.Root, AHostedRunner), Is.Empty);
    }

    /// <summary>
    /// A Windows version resource holds its text as two bytes a character, which is how the first scan over a
    /// real pack was still red after the plain-text hits were gone.
    /// </summary>
    [Test]
    public void NamedUnder_TheCheckoutWrittenAsTwoBytesACharacter_NamesThatFile()
    {
        File.WriteAllBytes(_build.PathOf(AnEngineAssembly), Encoding.Unicode.GetBytes(Worktree.Root));

        Assert.That(BuildMachineNames.NamedUnder(_build.Root, AHostedRunner), Does.Contain(
            $"{AnEngineAssembly}: {Worktree.Root}"));
    }
}
