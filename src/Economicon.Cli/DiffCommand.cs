// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// <c>econ diff</c>: how the state in one snapshot file differs from the state in another. Both states are
/// read back into a world of the modules that registered their stores (<see cref="SnapshotWorld"/>) and the
/// worlds are compared store by store, so a difference is in the state itself and not in how the two files
/// happened to be written. The exit code says whether there were any, so a script that compares a run
/// against a recorded one needs to read no output.
/// </summary>
internal static class DiffCommand
{
    public static int Run(string[] options, VerbHost host)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(host);

        var asked = DiffOptions.Parse(options, out var whyNot);
        if (asked is null)
        {
            host.Error.WriteLine(
                $"{whyNot}{(whyNot is null ? string.Empty : " ")}Usage: {Verbs.Diff.Usage}. "
                + $"Got: econ diff {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        var first = Read(asked.First, asked.MostBytes, host, out var refused);
        if (first is null)
        {
            return refused;
        }

        var second = Read(asked.Second, asked.MostBytes, host, out refused);
        return second is null ? refused : Compare(first, second, asked, host);
    }

    /// <summary>
    /// The snapshot in <paramref name="path"/>, or null with <paramref name="refused"/> the exit code to
    /// give after the reader's own account of why the file is no snapshot it can read has been printed.
    /// </summary>
    private static SavedWorld? Read(string path, int mostBytes, VerbHost host, out int refused)
    {
        try
        {
            using var file = File.OpenRead(path);
            refused = ExitCode.Ok;
            return SavedWorld.ReadFrom(file, SnapshotBounds.LargestChunkBytes, mostBytes);
        }
        catch (ByteFormatException refusal)
        {
            // The reader's own message says at which byte of which part it stopped; nothing here says it
            // better. The path goes in front of it, since two files are being read and only one failed.
            host.Error.WriteLine($"The snapshot '{path}' cannot be read: {refusal.Message}");
            refused = ExitCode.EngineError;
            return null;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            host.Error.WriteLine($"Cannot read the snapshot '{path}': {problem.Message}");
            refused = ExitCode.EngineError;
            return null;
        }
    }

    private static int Compare(SavedWorld first, SavedWorld second, DiffOptions asked, VerbHost host)
    {
        using var reading = new SnapshotWorld(host.Catalog, host.Time);
        using var report = new MemoryStream();
        StateDifferences differences;
        try
        {
            var into = TheTwoWorlds(reading, first, second, asked.Entities, out var whyNot);
            if (into is not ({ } firstWorld, { } secondWorld))
            {
                host.Error.WriteLine(whyNot);
                return ExitCode.EngineError;
            }

            differences = SavedWorldStateDiff.Between(
                first,
                second,
                firstWorld,
                secondWorld,
                StatePage.Of(SnapshotBounds.TheLimits, asked.From, asked.Limit));
        }
        catch (ByteFormatException refusal)
        {
            // A state is not its world's: the message says which store, and at which byte, said so.
            host.Error.WriteLine(refusal.Message);
            return ExitCode.EngineError;
        }

        DiffReportJson.Write(differences, report);
        var json = Encoding.UTF8.GetString(report.GetBuffer(), 0, (int)report.Length);
        if (asked.Json)
        {
            JsonAnswer.Write(host.Output, json);
        }
        else
        {
            AnswerText.Write(json, host.Output);
        }

        return differences.Total > 0 ? ExitCode.DifferencesFound : ExitCode.Ok;
    }

    // A world for each state, built but not restored into: the diff reads each state back as it walks it.
    // Null where either snapshot holds a store no module of the catalog registers, with that refusal.
    private static (World First, World Second)? TheTwoWorlds(
        SnapshotWorld reading, SavedWorld first, SavedWorld second, int mostEntities, out string? whyNot)
    {
        var firstWorld = reading.Building(first, mostEntities, out whyNot);
        if (firstWorld is null)
        {
            return null;
        }

        var secondWorld = reading.Building(second, mostEntities, out whyNot);
        return secondWorld is null ? null : (firstWorld, secondWorld);
    }
}
