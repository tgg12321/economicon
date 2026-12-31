// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>Removes the shared optimised econ when the run ends, since no one fixture that runs it owns it.</summary>
[SetUpFixture]
public sealed class OptimisedEconRemoval
{
    [OneTimeTearDown]
    public void RemoveTheBuild() => OptimisedEcon.Release();
}
