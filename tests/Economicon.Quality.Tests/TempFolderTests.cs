// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

public class TempFolderTests
{
    [Test]
    public async Task WithoutLinks_OfAPathThroughALink_IsThePathItLeadsTo()
    {
        using var folder = ScratchFolder.CreateOutsideTheRepository();
        Directory.CreateDirectory(folder.PathOf("real/inside"));
        var link = await LinkedFolder.ToAsync(folder.PathOf("real"));
        try
        {
            Assert.That(
                TempFolder.WithoutLinks(Path.Combine(link, "inside")),
                Is.EqualTo(folder.PathOf(Path.Combine("real", "inside"))));
        }
        finally
        {
            LinkedFolder.Delete(link);
        }
    }
}
