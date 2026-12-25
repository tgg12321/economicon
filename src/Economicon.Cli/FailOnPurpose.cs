// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Economicon.Cli;

/// <summary>
/// The failure a verb was asked for on its command line (<c>--crash</c>). It is raised where no catch of the
/// verb's own covers it, so what ends the process is the crash guard and nothing else: the one way to see a
/// real report of econ's own making, which is how the guard is tested across processes and how an agent
/// produces a report on demand without a game.
/// </summary>
internal static class FailOnPurpose
{
    /// <summary>What such a failure says, which its report holds as the error.</summary>
    public const string WhatItSays = "econ was asked on its command line to fail on purpose";

    /// <summary>Fails, now, on the thread that calls it.</summary>
    [DoesNotReturn]
    public static void Now() => throw new InvalidOperationException(WhatItSays);

    /// <summary>
    /// Fails with <paramref name="secret"/> in the message, which stands for the error that quotes what it
    /// was answering when it failed: the report has to hold the failure and none of the secret
    /// (<see cref="Reports.CrashGuard.KeepOutOfReports"/>).
    /// </summary>
    [DoesNotReturn]
    public static void NowCarrying(string secret) =>
        throw new InvalidOperationException($"{WhatItSays}, while answering for {secret}");
}
