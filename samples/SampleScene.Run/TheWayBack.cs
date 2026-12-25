// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Reports;
using Economicon.Session;
using Economicon.Sim;

namespace SampleScene.Run;

/// <summary>
/// The save a crashed run of the sample sends the player back to. A game saves where and when it chooses;
/// the sample saves once, on the simulation thread and on the tick before the one it was asked to fail on,
/// and tells the crash guard where it wrote it - which is the whole of what a game does to have a way back
/// from a crash. Only a run asked to fail saves at all.
/// </summary>
internal static class TheWayBack
{
    /// <summary>What the sample calls the save it writes, beside the reports of the run that wrote it.</summary>
    public const string FileName = "the-sample-before-it-failed.esav";

    /// <summary>
    /// Writes the world and its session to <see cref="FileName"/> under <paramref name="reportsFolder"/> and
    /// tells <paramref name="guard"/>, so that the report of the crash that follows names it as the way back.
    /// On the simulation thread, which owns the world: a snapshot read from anywhere else would be of a world
    /// mid-tick.
    /// </summary>
    public static void SaveIt(World world, PlaySession session, string reportsFolder, CrashGuard guard)
    {
        var file = Path.Combine(reportsFolder, FileName);
        Directory.CreateDirectory(reportsFolder);
        using (var save = File.Create(file))
        {
            SaveWriter.Write(save, new SaveContents
            {
                Snapshot = WorldSnapshot.Of(world),
                Modules = SavedModule.AllOf(world),
                Stores = SavedStoreVersion.AllOf(world),
                Session = session.StateToSave(),
            });
        }

        // After the file is closed and not before: a report names a save a player can open, and a save still
        // being written is not one.
        guard.SaveWritten(file);
    }
}
