// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.Quality.Tests;

[Category("Slow")]
public class RunningCommandTests
{
    /// <summary>
    /// A hosted run that times out leaves nothing else to look at: which test a nested check was in when it
    /// was stopped is only in what the check had printed by then.
    /// </summary>
    [Test]
    public async Task WaitAsync_AProgramStoppedAtItsTimeout_ReportsWhatItHadPrinted()
    {
        using var running = RunningCommand.Start(
            TestContext.CurrentContext.WorkDirectory,
            "pwsh",
            ["-NoProfile", "-Command", "Write-Output 'got this far'; Start-Sleep -Seconds 600"]);

        var stopped = await Assert.ThrowsAsync<TimeoutException>(() => running.WaitAsync(TimeSpan.FromSeconds(15)));

        Assert.That(stopped!.Message, Does.Contain("It had printed: got this far"));
    }

    [Test]
    public async Task WaitAsync_OnOutputHeldByAProgramThatOutlivesTheKill_SaysWhoHoldsItAndThatTheProgramHadEnded()
    {
        var (program, arguments, holder) = OperatingSystem.IsWindows()
            ? ("cmd", new[] { "/c", "echo got this far& start /b cmd /c start /b ping -n 20 127.0.0.1" }, "PING.EXE")
            : ("perl", ["-e", "$| = 1; print 'got this far'; if (!fork) { setpgrp(0, 0); sleep 20; }"], "");
        using var running = RunningCommand.Start(TestContext.CurrentContext.WorkDirectory, program, arguments);

        var stopped = await Assert.ThrowsAsync<TimeoutException>(() => running.WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.That(
            stopped!.Message,
            Does.Contain("had ended by itself").And.Contain("It had printed: got this far")
                .And.Contain($"still held by: {holder}"));
    }
}
