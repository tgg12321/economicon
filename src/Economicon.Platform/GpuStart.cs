// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace Economicon.Platform;

/// <summary>
/// How a run reached its GPU device: every driver it asked SDL for, in the order it asked, with the reason
/// each one failed, and the driver the device it got runs on. A game shows it to a player whose first driver
/// did not work, and a report carries it so a start-up that fell back says so.
/// </summary>
public sealed class GpuStart
{
    private const string Direct3D12 = "direct3d12";
    private const string Vulkan = "vulkan";
    private const string ThePickItself = "the driver SDL picks itself";

    internal GpuStart(ImmutableArray<GpuDriverAttempt> tried, string used)
    {
        Tried = tried;
        Used = used;
    }

    /// <summary>Every driver asked for, in the order it was asked for. Never empty.</summary>
    public ImmutableArray<GpuDriverAttempt> Tried { get; }

    /// <summary>SDL's name for the driver the device runs on: direct3d12, vulkan or metal.</summary>
    public string Used { get; }

    /// <summary>
    /// The driver the start-up asked SDL for first, or null where it named none and SDL picked. The driver a
    /// player chose, or the platform's first, until something keeps it from starting.
    /// </summary>
    public string? AskedFor => Tried[0].Driver;

    /// <summary>True when the first driver asked for did not work and another was tried in its place.</summary>
    public bool FellBack => Tried.Length > 1;

    /// <summary>
    /// The one entry of an order that names no driver: SDL then takes the driver from its own SDL_GPU_DRIVER
    /// environment variable, or else the first of its backends that works. A property rather than a static
    /// field, which this assembly holds none of (design principle 4).
    /// </summary>
    internal static ImmutableArray<string?> SdlsOwnPick => [null];

    /// <summary>
    /// The drivers the engine names at start-up, in the order it tries them. Windows is the only platform it
    /// names one on: Direct3D 12 is the default there and Vulkan the backup (goal.md, *Why*; the owner chose
    /// it in m4-d3d12-frame-budget, Q2). Everywhere else it names none, so SDL's own pick stands and Linux
    /// and macOS keep the driver they have.
    /// </summary>
    internal static ImmutableArray<string?> OrderOn(OSPlatform platform) =>
        platform == OSPlatform.Windows ? [Direct3D12, Vulkan] : SdlsOwnPick;

    /// <summary>The order for the system this process runs on.</summary>
    internal static ImmutableArray<string?> OrderOnThisSystem =>
        OrderOn(
            OperatingSystem.IsWindows() ? OSPlatform.Windows
            : OperatingSystem.IsMacOS() ? OSPlatform.OSX
            : OSPlatform.Linux);

    /// <summary>
    /// Asks <paramref name="askSdlForADevice"/> for a device on each driver of <paramref name="order"/> until
    /// one gives it, and gives back what each driver answered. SDL itself already walks past a backend that
    /// cannot prepare when it picks for us, but a backend that prepares and then fails to create a device
    /// ends its selection with nothing (work/gpu-driver-choice/progress.md, T1), which is what this walks past.
    /// </summary>
    /// <param name="order">The drivers to ask for, in order. A null entry leaves the driver to SDL.</param>
    /// <param name="askSdlForADevice">
    /// Creates the device on the driver it is given, and gives back the reason SDL would not, or null when
    /// the device was created. The last driver it is asked for is the one the device runs on.
    /// </param>
    internal static ImmutableArray<GpuDriverAttempt> Walk(
        ImmutableArray<string?> order,
        Func<string?, string?> askSdlForADevice)
    {
        var tried = ImmutableArray.CreateBuilder<GpuDriverAttempt>(order.Length);
        foreach (var driver in order)
        {
            var failure = askSdlForADevice(driver);
            tried.Add(new GpuDriverAttempt(driver, failure));
            if (failure is null)
            {
                break;
            }
        }

        return tried.ToImmutable();
    }

    /// <summary>
    /// What to tell a player when no driver started: every driver tried, in the order it was tried, each with
    /// the reason it gave, because the one that matters is rarely the last.
    /// </summary>
    internal static string NoDriverStarted(ImmutableArray<GpuDriverAttempt> tried) =>
        "SDL could not create a GPU device on any of the drivers tried: "
        + string.Join("; ", tried.Select(attempt => $"{attempt.Driver ?? ThePickItself}: {attempt.Failure}"));
}
