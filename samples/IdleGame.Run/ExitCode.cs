// SPDX-License-Identifier: AGPL-3.0-only

namespace IdleGame.Run;

/// <summary>
/// What a run tells whoever started it, numbered as <c>econ</c>'s codes are (design section 9) so one script
/// can read a run of the game and an engine verb the same way.
/// </summary>
internal static class ExitCode
{
    /// <summary>The run played the game and stopped when it was asked to.</summary>
    public const int Ok = 0;

    /// <summary>The run started but did not play: its content, its world or its frames failed.</summary>
    public const int CheckFailed = 1;

    /// <summary>The command line asked for something a run does not take.</summary>
    public const int UsageError = 2;

    /// <summary>This machine cannot render: the window system or the GPU driver could not be reached.</summary>
    public const int SdlFailed = 3;
}
