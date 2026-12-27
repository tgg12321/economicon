// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Mercator.Core;

namespace Mercator.Host.Tests;

/// <summary>A row of the dial list a screen shows: the dial it came from and what it reads.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Dial
{
    public long Sensor;

    public Fixed64 Pressure;
}
