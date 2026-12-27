// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// One driver a start-up asked SDL for: SDL's name for it, or null where the engine named none and left SDL
/// to pick, together with the reason SDL gave when no device came of it.
/// </summary>
/// <param name="Driver">SDL's name for the driver, or null for the driver SDL picks itself.</param>
/// <param name="Failure">The reason SDL gave, or null when the device was created on this driver.</param>
public readonly record struct GpuDriverAttempt(string? Driver, string? Failure);
