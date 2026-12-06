// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests;

/// <summary>A time source that stands still until the test moves it.</summary>
internal sealed class FakeTime : TimeProvider
{
    public long Timestamp { get; set; }

    public override long GetTimestamp() => Timestamp;
}
