// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Removes the shared pack when the run ends. The fixtures that read the packages run in parallel and any of
/// them may be the one that packed, so no single fixture can own the folder.
/// </summary>
[SetUpFixture]
public sealed class PackedFeedRemoval
{
    [OneTimeTearDown]
    public void RemoveThePack() => PackedFeed.Release();
}
