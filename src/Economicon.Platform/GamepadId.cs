// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Platform;

/// <summary>
/// Which gamepad: the number the system gives a device when it arrives. It is never given to a second device,
/// so a pad pulled out and plugged in again arrives under a new id and nothing holding the old one mistakes
/// the two (work/m4-platform-input/progress.md, T4).
/// </summary>
public readonly struct GamepadId : IEquatable<GamepadId>
{
    public GamepadId(uint number) => Number = number;

    /// <summary>The number itself, as the input state's JSON and the log carry it.</summary>
    public uint Number { get; }

    public static bool operator ==(GamepadId left, GamepadId right) => left.Equals(right);

    public static bool operator !=(GamepadId left, GamepadId right) => !left.Equals(right);

    public bool Equals(GamepadId other) => Number == other.Number;

    public override bool Equals(object? obj) => obj is GamepadId other && Equals(other);

    public override int GetHashCode() => Number.GetHashCode();

    public override string ToString() => Number.ToString(CultureInfo.InvariantCulture);
}
