// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.RenderSmoke;

/// <summary>What the program leaves behind for the shell, numbered as <c>econ</c>'s are (design section 9).</summary>
internal static class ExitCode
{
    public const int Ok = 0;
    public const int CheckFailed = 1;
    public const int UsageError = 2;
    public const int SdlFailed = 3;
}
