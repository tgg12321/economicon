// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// A reload a world has applied, as a host, a run report or a control client reads it back: when the swap
/// happened and what content the world has been running on since.
/// </summary>
/// <param name="Tick">The tick the swap happened at the start of, which the command named as its target.</param>
/// <param name="Number">The staging the command was for (<see cref="ContentReload.Number"/>).</param>
/// <param name="Fingerprint">
/// The <see cref="ContentFingerprint.Value"/> of the content now in use.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AppliedReload(long Tick, long Number, ulong Fingerprint);
