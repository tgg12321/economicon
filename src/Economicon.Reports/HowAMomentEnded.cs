// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>What became of a moment request once it was no longer collecting.</summary>
public enum HowAMomentEnded
{
    /// <summary>The manifest was written, so the bundle beside it is a report a reader will find.</summary>
    Published,

    /// <summary>The player gave the request up. Nothing of it was kept.</summary>
    Cancelled,

    /// <summary>A stage of it could not be finished, and <see cref="MomentThatEnded.Stage"/> says which.</summary>
    Failed,
}
