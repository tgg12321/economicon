// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using Economicon.Core;

namespace Economicon.Core.Tests;

public class EngineInfoTests
{
    [Test]
    public void ContractVersion_IsNonNegative() => Assert.That(EngineInfo.ContractVersion, Is.GreaterThanOrEqualTo(0));
}
