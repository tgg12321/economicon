// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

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
}
