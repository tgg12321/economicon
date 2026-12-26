// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The idle game's account of the engine, held to the engine and to the game: every part of the engine is on
/// the game's table, the table names no part the engine has dropped, each row says which subsystem of the
/// architecture the part belongs to, a part the game does not reach is excused with a reason, and a part the
/// table says the game uses is named by a file the game really compiles it into
/// (work/m7-acceptance/goal.md, *Done when*, "Every subsystem is used").
/// </summary>
public class IdleGamePartsTests
{
    [Test]
    public void TheTable_AgainstTheEnginesProjects_HoldsARowForEveryPublicAssembly() =>
        Assert.That(
            EngineMap.PublicAssemblies().Except(
                IdleGameParts.Rows().Select(static row => row.Assembly),
                StringComparer.Ordinal),
            Is.Empty,
            $"{IdleGameParts.Readme} holds no row for these, which declare a public API in src, so the game "
                + "neither uses them nor says why it does not.");

    [Test]
    public void TheTable_AgainstTheEnginesProjects_NamesNoAssemblyTheEngineNoLongerHas() =>
        Assert.That(
            IdleGameParts.Rows().Select(static row => row.Assembly)
                .Except(EngineMap.PublicAssemblies(), StringComparer.Ordinal),
            Is.Empty,
            $"{IdleGameParts.Readme} has a row for these, which no project of src declares a public API for.");

    [Test]
    public void TheTable_NamesEverySubsystemOfTheArchitecture() =>
        Assert.That(
            IdleGameParts.Subsystems.Except(
                IdleGameParts.Rows().Select(static row => row.Subsystem),
                StringComparer.Ordinal),
            Is.Empty,
            $"No row of {IdleGameParts.Readme} is listed under these subsystems of the architecture, so the "
                + "table does not account for the whole engine.");

    [Test]
    public void EveryRow_IsListedUnderASubsystemOfTheArchitecture() =>
        Assert.That(
            IdleGameParts.Rows()
                .Where(static row => !IdleGameParts.Subsystems.Contains(row.Subsystem, StringComparer.Ordinal))
                .Select(static row => $"{row.Assembly} ({row.Subsystem})"),
            Is.Empty,
            $"{IdleGameParts.Readme} lists these under something the architecture has no subsystem of that "
                + "name for.");

    [Test]
    public void EveryRow_SaysWhereTheGameUsesThePartOrWhyItDoesNot() =>
        Assert.That(
            IdleGameParts.Rows().Where(static row => row.Use.Length == 0)
                .Select(static row => row.Assembly),
            Is.Empty,
            $"A row of {IdleGameParts.Readme} leaves empty the column saying where the game uses the part.");

    [Test]
    public void EveryPartNoProjectOfTheGameReaches_IsARowWithAReasonAndNoFile()
    {
        var unreached = IdleGameParts.Rows()
            .Where(row => !IdleGameParts.PartsTheGameReaches().Contains(row.Assembly, StringComparer.Ordinal));

        Assert.That(
            unreached.Where(static row => IdleGameParts.FilesNamedIn(row.Use).Length > 0)
                .Select(static row => row.Assembly),
            Is.Empty,
            $"{IdleGameParts.Readme} names a file for these, but no project of the game references them, so "
                + "the file cannot be compiling against them.");
    }

    [Test]
    public void EveryFileTheTableNames_IsAFileOfTheGameOnDisk() =>
        Assert.That(
            IdleGameParts.Rows().SelectMany(static row => IdleGameParts.FilesNamedIn(row.Use))
                .Where(static file =>
                    IdleGameParts.ProjectHolding(file) is null
                    || !File.Exists(Path.Combine(Worktree.Root, file))),
            Is.Empty,
            $"{IdleGameParts.Readme} names these, which are not files of the game's own projects.");

    [Test]
    public void EveryFileTheTableNames_NamesThePartItIsListedAgainst() =>
        Assert.That(
            IdleGameParts.Rows()
                .SelectMany(static row => IdleGameParts.FilesNamedIn(row.Use)
                    .Where(file => !IdleGameParts.Names(file, row.Assembly))
                    .Select(file => $"{file} ({row.Assembly})")),
            Is.Empty,
            $"{IdleGameParts.Readme} says the game uses a part in these files, which do not name it.");

    [Test]
    public void EveryPartTheTableSaysTheGameUses_IsReachedByTheProjectOfTheFileItNames() =>
        Assert.That(
            IdleGameParts.Rows()
                .SelectMany(static row => IdleGameParts.FilesNamedIn(row.Use)
                    .Select(file => (File: file, Project: IdleGameParts.ProjectHolding(file), row.Assembly))
                    .Where(named => named.Project is not null
                        && !IdleGameParts.PartsReachedFrom(named.Project).Contains(named.Assembly, StringComparer.Ordinal))
                    .Select(named => $"{named.File} ({named.Assembly})")),
            Is.Empty,
            $"{IdleGameParts.Readme} says the game uses a part in these files, whose project references "
                + "nothing that reaches it.");
}
