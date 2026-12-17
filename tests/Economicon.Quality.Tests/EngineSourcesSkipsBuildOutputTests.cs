// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

public sealed class EngineSourcesSkipsBuildOutputTests
{
    [TestCase("obj/Debug/net10.0/X.cs", false)]
    [TestCase("bin/X.cs", false)]
    [TestCase("Sub/OBJ/X.cs", false)]
    [TestCase("Sub/BiN/X.cs", false)]
    [TestCase(@"Sub\obj\X.cs", false)]
    [TestCase(@"BIN\X.cs", false)]
    [TestCase("Objects/X.cs", true)]
    [TestCase("Sub/X.cs", true)]
    [TestCase("X.cs", true)]
    [TestCase("binary/X.cs", true)]
    [TestCase("Sub/obj.cs", true)]
    public void SourcePaths_ExcludeBuildOutputDirectories(string relativePath, bool expected)
    {
        Assert.That(EngineSources.IsSource(relativePath), Is.EqualTo(expected));
    }
}
