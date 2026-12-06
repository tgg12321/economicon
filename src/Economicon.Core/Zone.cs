// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>An open profiler zone. Disposing it closes the zone: <c>using var _ = profiler.OpenZone("name");</c></summary>
public readonly ref struct Zone
{
    private readonly Profiler _profiler;
    private readonly string _name;
    private readonly long _start;

    internal Zone(Profiler profiler, string name, long start)
    {
        _profiler = profiler;
        _name = name;
        _start = start;
    }

    public void Dispose() => _profiler.Close(_name, _start);
}
