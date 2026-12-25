// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.CrashSmoke;

/// <summary>
/// What the program leaves behind for the shell, numbered as <c>econ</c>'s are (design section 9). A run that
/// was asked to crash leaves <see cref="Economicon.Reports.CrashGuard.ExitCode"/> instead, which the guard
/// and not this program decides.
/// </summary>
internal static class ExitCode
{
    /// <summary>The run did what it was asked: it handled its own error, or it was asked to handle one.</summary>
    public const int Ok = 0;

    /// <summary>The run was asked to crash and came back from it, so nothing was proved.</summary>
    public const int CheckFailed = 1;

    public const int UsageError = 2;
}
