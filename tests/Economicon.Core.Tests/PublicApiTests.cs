// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class PublicApiTests
{
    [Test]
    public Task EconomiconCore_PublicApi_MatchesTheGoldenFile()
    {
        var settings = new VerifySettings();

        // The gate and the autopilot run unattended: a mismatch must fail with the diff in its message, not
        // open a diff tool and wait.
        settings.DisableDiff();

        return Verify(PublicApiListing.Of(typeof(EngineInfo).Assembly.GetTypes()), settings);
    }
}
