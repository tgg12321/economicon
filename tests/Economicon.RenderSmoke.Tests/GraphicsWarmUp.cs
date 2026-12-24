// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

/// <summary>
/// Runs one whole hosted run - start SDL, create the GPU device, draw a frame, shut down - before any test
/// does. What this pays is the process meeting graphics for the first time rather than anything a test does,
/// and each of it is paid once: loading and jitting the host, renderer and platform assemblies, loading SDL's
/// native library, and the driver creating this process's first GPU device. Measured by running the fast
/// gate's first pass, those costs are about 2.5 s on the owner's PC when ten other test hosts are building
/// their own worlds beside this one, against 1.3 s for the same run once warm. Paid here they belong to the
/// harness, so no test carries them and they cannot push a fast test over the gate's three-second limit -
/// which they did to whichever test ran first, Pause_WhileTheWorldRuns_HoldsTheTickItAnswersWhileFramesGoOn,
/// at 3.8 s against 0.4 s for that same test run on its own.
/// </summary>
[SetUpFixture]
public class GraphicsWarmUp
{
    [OneTimeSetUp]
    public void RunOneHostedRunOnce()
    {
        // Disposed here, so SDL is shut down again and each test's own run owns the thread it was built on:
        // only one App may exist in a process at a time.
        using var run = new HostedRun();
        run.Ticks.Draw(HostedRun.Clear);
    }
}
