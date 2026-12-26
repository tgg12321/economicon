// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The guide test's own first failure, proven rather than assumed: a code block of the guide whose C# does
/// not compile has to turn the guide test red and name the block it came from. Without this test the whole
/// harness could be writing files nothing ever builds and every page would look green
/// (work/m7-new-game-guide/goal.md, <i>The guide is run</i>). The other failure the harness has to catch -
/// a file the guide and the game disagree on - costs no build and is in GuideBlockTests.
/// </summary>
[Category("Slow")]
public class GuideHarnessTests
{
    private const string Page = "9-fixture.md";

    /// <summary>A build of one tiny project; two minutes means something is stuck.</summary>
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    /// <summary>
    /// A page shaped like a page of the guide - a project, a file of code, and the build the guide tells the
    /// reader to run - whose code does not compile. The framework is named here rather than taken from the
    /// repository's settings because this folder is outside the checkout and inherits none of them, which is
    /// the point: nothing but the block's own C# decides whether the build fails.
    /// </summary>
    private const string APageWhoseCodeDoesNotCompile = """
        ```xml file=Broken.csproj
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
        </Project>
        ```

        ```csharp file=Broken.cs
        public class Broken
        {
            public int Half() => "not a number";
        }
        ```

        ```pwsh run
        dotnet build Broken.csproj
        ```
        """;

    [Test]
    public async Task ABlockOfCodeThatDoesNotCompile_FailsTheGuideTest_NamingTheBlockItCameFrom()
    {
        using var folder = ScratchFolder.CreateOutsideTheRepository();
        var walk = new GuideWalk(folder.Root, timeout: BuildTimeout);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, APageWhoseCodeDoesNotCompile)));

        Assert.Multiple(() =>
        {
            Assert.That(fault!.Message, Does.Contain("dotnet build Broken.csproj"));

            // The block the harness last wrote, which is the one to fix, and the compiler's own reason.
            Assert.That(fault.Message, Does.Contain("9-fixture.md:9").And.Contain("Broken.cs"));
            Assert.That(fault.Message, Does.Contain("CS0029"));
        });
    }
}
