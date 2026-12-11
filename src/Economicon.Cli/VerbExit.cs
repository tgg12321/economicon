// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// One exit code a verb can leave behind and what it means there (design section 9: 0 ok, 1 the work's own
/// failure, 2 a usage error, 3 an engine error). A verb lists only the codes it can actually return, so a
/// script knows what to branch on.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct VerbExit(int Code, string Means)
{
    /// <summary>The usual meanings, named once so two verbs that mean the same thing say it the same way.</summary>
    public static VerbExit Ok(string means) => new(ExitCode.Ok, means);

    public static VerbExit UsageError(string means) => new(ExitCode.UsageError, means);

    public static VerbExit EngineError(string means) => new(ExitCode.EngineError, means);
}
