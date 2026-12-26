// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleScreen.Run;

/// <summary>
/// What a run tells whoever started it, numbered as <c>econ</c>'s codes are (design section 9) so one script
/// can read a sample run and an engine verb the same way.
/// </summary>
internal static class ExitCode
{
    /// <summary>The run laid out and drew the screen it was asked for.</summary>
    public const int Ok = 0;

    /// <summary>The run started but did not draw it: the picture, if one was asked for, was not written.</summary>
    public const int CheckFailed = 1;

    /// <summary>The command line asked for something a run does not take.</summary>
    public const int UsageError = 2;

    /// <summary>This machine cannot render: the window system or the GPU driver could not be reached.</summary>
    public const int SdlFailed = 3;
}
