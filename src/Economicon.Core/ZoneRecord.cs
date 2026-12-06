// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One closed profiler zone. <paramref name="Start"/> and <paramref name="Duration"/> are in timestamp units
/// of the time source the <see cref="Profiler"/> was given.
/// </summary>
public readonly record struct ZoneRecord(string Name, long Start, long Duration);
