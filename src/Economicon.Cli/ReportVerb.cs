// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What <c>econ report</c> was asked to do with the crash reports a folder holds.</summary>
internal enum ReportVerb
{
    /// <summary>Every report in the folder, newest first, a page at a time.</summary>
    List,

    /// <summary>One report whole, by its id or by the folder it is in.</summary>
    Read,
}
