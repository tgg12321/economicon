// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// A path as a report names it, and the path it stands for here. A report carries no folder of the person at
/// the PC (goal.md, "Private by default"), so what it names is either one of its own files, beside its
/// manifest, or a path under the name of a folder - <c>&lt;home&gt;</c> or <c>&lt;temp&gt;</c>. A game
/// offering the way back, and a tool reading a report, puts the folder back through here.
/// </summary>
public static class ReportedPath
{
    /// <summary>
    /// What <paramref name="named"/> is on this machine: the folder its name stands for, with the rest of the
    /// path under it. A path that names no folder is answered as it is, and a report of a run on another
    /// machine resolves to this machine's folders, which is as close as any reader can get to it.
    /// </summary>
    public static string OnThisMachine(string named) => PrivateText.Resolved(named);
}
