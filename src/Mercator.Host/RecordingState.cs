// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host;

/// <summary>How far a recording has come.</summary>
public enum RecordingState
{
    /// <summary>The encoder is being opened; no frame is taken yet.</summary>
    Starting,

    /// <summary>Frames are being taken.</summary>
    Recording,

    /// <summary>No more frames are taken; the last ones are being written.</summary>
    Finishing,

    /// <summary>The whole recording is at its path.</summary>
    Finished,

    /// <summary>It was given up as asked, and nothing of it is left.</summary>
    Cancelled,

    /// <summary>It could not be made, and nothing of it is left. The status says why.</summary>
    Failed,
}
