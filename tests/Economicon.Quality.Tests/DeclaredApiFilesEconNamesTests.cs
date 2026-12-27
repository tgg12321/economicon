// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The declared public API files <c>econ info --json</c> gives each engine assembly are the files that really
/// sit beside its project (design section 12). econ answers names rather than paths, so without this the
/// names could drift from the files the build checks the API against and the JSON would send a reader
/// looking for a file that is not there (work/m5-game-ui-tools/goal.md, *Done when*, "Visibility").
/// </summary>
public class DeclaredApiFilesEconNamesTests
{
    /// <summary>The program's own project, which declares no public API: nothing compiles against econ.</summary>
    private const string TheProgram = "econ";
    private const string TheProgramsProject = "src/Economicon.Cli";

    [Test]
    public void EveryApiFileEconNames_SitsBesideThatAssemblysProject()
    {
        var named = EngineDescription.OfThisBuild().Assemblies
            .Where(assembly => assembly.PublicApi is not null)
            .SelectMany(assembly => assembly.PublicApi!.Select(file => $"src/{assembly.Name}/{file}"));

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.Not.Empty);
            foreach (var path in named)
            {
                Assert.That(
                    File.Exists(Path.Combine(Worktree.Root, path)),
                    Is.True,
                    $"econ names {path}, which is not in the repository");
            }
        });
    }

    // The exception the field's absence stands for: the program declares no API, and its project has no such
    // file to declare one in. A PublicAPI file appearing beside it would mean econ should name it after all.
    [Test]
    public void TheProgramEconNamesNoApiFileFor_HasNoneBesideItsProject()
    {
        var program = EngineDescription.OfThisBuild().Assemblies
            .Single(assembly => string.Equals(assembly.Name, TheProgram, StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(program.PublicApi, Is.Null);
            Assert.That(
                Directory.EnumerateFiles(Path.Combine(Worktree.Root, TheProgramsProject), "PublicAPI.*.txt"),
                Is.Empty);
        });
    }
}
