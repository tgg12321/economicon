// SPDX-License-Identifier: AGPL-3.0-only

namespace IdleGame.Soak;

/// <summary>
/// What a soak tells whoever started it, numbered as <c>econ</c>'s codes are (design section 9) so one script
/// can read a soak of the game and an engine verb the same way.
/// </summary>
internal static class ExitCode
{
    /// <summary>Every seed played the ticks it was asked for and broke no rule.</summary>
    public const int Ok = 0;

    /// <summary>A seed broke a rule, or the soak's content or world failed before it could play.</summary>
    public const int CheckFailed = 1;

    /// <summary>The command line asked for something a soak does not take.</summary>
    public const int UsageError = 2;
}
