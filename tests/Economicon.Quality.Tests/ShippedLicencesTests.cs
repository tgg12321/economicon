// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// <see cref="ShippedLicences"/> over folders written here rather than packed, so what it reports about a
/// build missing a licence is checked without publishing anything.
/// </summary>
public class ShippedLicencesTests
{
    private const string System = "win-x64";

    /// <summary>
    /// The shape a publish leaves: the library each assembly came from, and whether that library is a
    /// package somebody else wrote or a project of this repository.
    /// </summary>
    private const string Deps = """
        {
          "targets": {
            ".NETCoreApp,Version=v10.0/win-x64": {
              "runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.16": {
                "runtime": { "System.Private.CoreLib.dll": {} }
              },
              "Game/1.0.0": { "runtime": { "Game.dll": {} } },
              "NVorbis/0.10.5": { "runtime": { "lib/net8.0/NVorbis.dll": {} } }
            }
          },
          "libraries": {
            "runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.16": { "type": "runtimepack" },
            "Game/1.0.0": { "type": "project" },
            "NVorbis/0.10.5": { "type": "package" }
          }
        }
        """;

    private ScratchFolder _build = null!;

    [SetUp]
    public void WriteABuild()
    {
        _build = ScratchFolder.Create();
        _build.Write("Game.deps.json", Deps);
        _build.Write("release.json", $$"""{"system":"{{System}}","version":"1.0.0"}""");
        _build.Write("Game.dll", "");
        _build.Write("Game.exe", "");
        _build.Write("System.Private.CoreLib.dll", "");
        _build.Write("NVorbis.dll", "");
        _build.Write($"{ShippedLicences.Folder}/{ShippedLicences.OwnLicence}", "The game's own licence.");
        _build.Write($"{ShippedLicences.Folder}/NVorbis/LICENSE.txt", "MIT.");
        _build.Write($"{ShippedLicences.Folder}/Microsoft.NETCore.App.Runtime/LICENSE.txt", "MIT.");
    }

    [TearDown]
    public void RemoveTheBuild() => _build.Dispose();

    [Test]
    public void ABuildWithTheLicenceOfEveryDependency_HasNothingUncovered() =>
        Assert.That(ShippedLicences.UncoveredUnder(_build.Root), Is.Empty);

    /// <summary>
    /// The file is what a reader has to go on: the package that brought it is named too, because that is
    /// where the licence has to be recorded.
    /// </summary>
    [Test]
    public void ABuildMissingAPackagesLicence_NamesTheFileAndThePackage()
    {
        Directory.Delete(Path.Combine(_build.Root, ShippedLicences.Folder, "NVorbis"), true);

        var uncovered = ShippedLicences.UncoveredUnder(_build.Root);

        Assert.That(uncovered, Has.Count.EqualTo(1));
        Assert.That(uncovered[0], Does.StartWith("NVorbis.dll:").And.Contains("NVorbis"));
    }

    /// <summary>
    /// A licence file nobody wrote anything into is no licence: an empty one would otherwise pass every
    /// check while telling a player nothing.
    /// </summary>
    [Test]
    public void ABuildWhoseLicenceFileIsEmpty_CountsAsMissing()
    {
        _build.Write($"{ShippedLicences.Folder}/NVorbis/LICENSE.txt", "");

        Assert.That(ShippedLicences.UncoveredUnder(_build.Root), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// The program a player starts is in no dependency's file list - it is the .NET apphost under the
    /// game's name - so it is the .NET runtime's licence that has to be there for it.
    /// </summary>
    [Test]
    public void ABuildMissingTheDotnetRuntimesLicence_NamesTheProgramTooAndNotOnlyTheRuntimesFiles()
    {
        Directory.Delete(
            Path.Combine(_build.Root, ShippedLicences.Folder, "Microsoft.NETCore.App.Runtime"), true);

        var uncovered = ShippedLicences.UncoveredUnder(_build.Root);

        Assert.That(uncovered, Has.Count.EqualTo(2));
        Assert.That(uncovered, Has.Some.StartsWith("Game.exe:"));
    }

    /// <summary>
    /// The engine's and the game's own assemblies are covered by the one licence at the top of the folder,
    /// and a build that lost it has lost the licence of everything it is.
    /// </summary>
    [Test]
    public void ABuildMissingItsOwnLicence_NamesItsOwnAssemblies()
    {
        File.Delete(Path.Combine(_build.Root, ShippedLicences.Folder, ShippedLicences.OwnLicence));

        var uncovered = ShippedLicences.UncoveredUnder(_build.Root);

        Assert.That(uncovered, Has.Some.StartsWith("Game.dll:"));
    }
}
