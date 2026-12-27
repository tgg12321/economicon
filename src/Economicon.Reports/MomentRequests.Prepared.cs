// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <content>
/// What the press that asks for the first report of a run would otherwise do for the first time in the one
/// frame it is read in, done here instead, on a frame before it: a report's folder begun and removed again,
/// and one picture taken into a file of its own and removed as soon as it is written. Both cost milliseconds
/// the first time a process does them and a fraction of one after
/// (work/moment-report-frame/goal.md, <c>Done when</c>; progress.md, T7).
/// </content>
/// <remarks>
/// A piece at a time, counted rather than timed, and each latched where the press got there first: what a
/// frame had to make reads the same on a quiet PC and on one a game is running on
/// (.claude/rules/performance.md).
/// </remarks>
public sealed partial class MomentRequests
{
    // What a picture taken before any press is written into. A file and not a folder, so a start that found
    // one counts it among what this engine did not write and leaves it where it is, exactly as it does the
    // other files a game may keep in its reports folder (ReportsInTheFolder.TheMostRecentIn).
    private const string PreparedPictureFileName = "preparing.png";

    // Whether the folder the reports go in has been made, by the preparation or by the first press that
    // asked for a report. Latched: the press makes that folder itself where nothing prepared it, and a
    // caller preparing a piece a frame has nothing left to make once either has.
    private bool _theWayAReportBeginsWasMade;

    /// <summary>
    /// The file a picture taken before any press is written into, which is in the reports folder and goes
    /// again as soon as it is written (<see cref="RemoveThePreparedPicture"/>). The first picture of a run
    /// costs the frame it is taken in milliseconds the pictures after it do not, so whoever must not pay for
    /// that in the frame a player pressed a key in takes one into this file on a frame before the press.
    /// </summary>
    public string TheFilePreparedPictureGoesIn => Path.Combine(_reportsFolder, PreparedPictureFileName);

    /// <summary>
    /// Removes that file. Called from whichever thread wrote the picture, as soon as it is written: nothing
    /// reads it, and a file that will not go is litter a later start counts and leaves alone
    /// (<see cref="ReportsInTheFolder"/>).
    /// </summary>
    public void RemoveThePreparedPicture()
    {
        try
        {
            File.Delete(this.TheFilePreparedPictureGoesIn);
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }
    }

    /// <summary>
    /// How many pieces of the way a report begins have had to be made, which is the one folder the reports
    /// go in. A frame that raises this made that folder, which is disk in the frame a player is watching, so
    /// whoever must not pay for it there calls <see cref="PrepareTheWayAReportBegins"/> on a frame before the
    /// press and reads this to see that the press made nothing (.claude/rules/performance.md).
    /// </summary>
    public int PiecesOfTheWayAReportBeginsMade => _theWayAReportBeginsWasMade ? 1 : 0;

    /// <summary>
    /// Makes that piece where it has not been made, answering whether it had to: a report's folder begun
    /// here, on a folder of its own that is removed again, rather than for the first time by the press that
    /// asks for the first report. No request is begun and nothing is written, so a caller calls it on a
    /// frame before the press and the press that follows makes nothing. A folder that cannot be made is left
    /// to the press, which refuses that press with the system's own reason as it did before.
    /// </summary>
    /// <remarks>
    /// Called from the thread the press is read on, as <see cref="TryBegin"/> is, and takes no lock for that
    /// reason: the one field it latches is that thread's.
    /// </remarks>
    public bool PrepareTheWayAReportBegins()
    {
        if (_theWayAReportBeginsWasMade)
        {
            return false;
        }

        _theWayAReportBeginsWasMade = true;

        // Nothing is reported where this fails and nothing is thrown: a reports folder that cannot be made
        // is a refusal the press itself is told, with the system's own reason, and a frame that was only
        // preparing has nobody to tell (TryMakeTheFolder). All a failure costs is that the press pays what
        // this would have.
        // The whole of it, on a folder of its own: a report's folder is begun exactly as a press begins one -
        // the name made from the clock, the folder made on disk - and then removed again, nothing having
        // been written into it. Walking only part of it buys nothing; making the folder ahead and nothing
        // else left the first press paying the same 3.8 ms it always had (progress.md, T7).
        if (!TryMakeTheFolder(out var walked, out _))
        {
            return true;
        }

        try
        {
            // Not recursive, so it goes only while it is the empty folder this just made: a folder with
            // anything in it is not this one, and is left exactly where it is.
            Directory.Delete(walked.Folder);
        }
        catch (IOException)
        {
            // A folder that will not go is litter a later start removes, and never a frame's to answer for
            // (ReportsInTheFolder.TheMostRecentIn).
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }

        return true;
    }
}
