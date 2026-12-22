// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Host.Tests;

/// <summary>A row of the dial list a screen shows: the dial it came from and what it reads.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Gauge
{
    public long Sensor;

    public Fixed64 Pressure;
}
