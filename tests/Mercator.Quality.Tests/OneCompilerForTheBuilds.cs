// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// Gives the builds these tests start one compiler server to share, in a session that has turned sharing off. An
/// agent's session has (<c>agent-job.ps1</c>), so that no build uses a server running outside the job that keeps
/// agents off the game's processors. Without one every project starts the compiler and its analyzers cold: on a
/// busy PC one base build alone took 151 s that way, past its two minutes, and 32 s with a warm server.
/// </summary>
/// <remarks>
/// A server of its own name keeps to what the session asked for: a build of these tests starts it, so it is in
/// the session's job, no build outside this test program finds it, and it ends with the test program
/// (<see cref="ProgramsLeftRunning"/>).
/// </remarks>
[SetUpFixture]
public sealed class OneCompilerForTheBuilds
{
    // MSBuild reads the environment as properties, so these reach every build, those a script starts included.
    private const string SharingProperty = "UseSharedCompilation";
    private const string ServerNameProperty = "SharedCompilationId";

    [OneTimeSetUp]
    public void NameAServerWhereSharingIsOff()
    {
        if (string.Equals(Environment.GetEnvironmentVariable(SharingProperty), "false", StringComparison.OrdinalIgnoreCase))
        {
            Environment.SetEnvironmentVariable(SharingProperty, "true");
            Environment.SetEnvironmentVariable(
                ServerNameProperty, FormattableString.Invariant($"mercator-tests-{Environment.ProcessId}"));
        }
    }
}
