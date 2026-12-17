// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

public sealed class EngineSourcesSkipsBuildOutputTests
{
    [TestCase("obj/Debug/net10.0/X.cs", false)]
    [TestCase("bin/X.cs", false)]
    [TestCase("bin", true)]
    [TestCase("Sub/OBJ/X.cs", true)]
    [TestCase("Sub/BiN/X.cs", true)]
    [TestCase(@"Sub\obj\X.cs", true)]
    [TestCase(@"BIN\X.cs", false)]
    [TestCase("Objects/X.cs", true)]
    [TestCase("Sub/X.cs", true)]
    [TestCase("X.cs", true)]
    [TestCase("binary/X.cs", true)]
    [TestCase("Sub/obj.cs", true)]
    public void IsSource_OfAPathInTheProject_IsFalseOnlyUnderItsTopBinOrObj(string relativePath, bool expected)
    {
        Assert.That(EngineSources.IsSource(relativePath), Is.EqualTo(expected));
    }
}
