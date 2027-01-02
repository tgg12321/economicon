// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host;

/// <summary>What turns a recording's pictures into a file.</summary>
public enum RecordingEncoder
{
    /// <summary>The first of the others that works here, in the order they stand below.</summary>
    Automatic,

    /// <summary>The graphics card's own encoder, through Windows.</summary>
    GraphicsCard,

    /// <summary>Windows' encoder on the processor.</summary>
    Software,

    /// <summary>An ffmpeg the player has installed.</summary>
    Ffmpeg,

    /// <summary>Numbered PNG files in a folder, which need no encoder.</summary>
    Pictures,
}
