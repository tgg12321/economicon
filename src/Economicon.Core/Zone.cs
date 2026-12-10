// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>An open profiler zone. Disposing it closes the zone: <c>using var _ = profiler.OpenZone("name");</c></summary>
public readonly ref struct Zone
{
    // None for a zone opened while its profiler was not capturing: closing it does nothing.
    private readonly ZoneRing? _ring;
    private readonly string _name;
    private readonly long _start;

    internal Zone(ZoneRing ring, string name, long start)
    {
        _ring = ring;
        _name = name;
        _start = start;
    }

    public void Dispose() => _ring?.Close(_name, _start);
}
