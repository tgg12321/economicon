// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// The one owner of SDL's process-wide state: SDL itself and the GPU device, with no window. Whoever builds
/// the host creates it and hands it on; nothing reaches it through a static. One may exist in a process at a
/// time.
/// </summary>
public sealed unsafe class App : IDisposable
{
    // The forms the engine's shaders are compiled to, one per backend: SDL offers a backend only when the
    // app says it can supply that backend's shader format.
    private const SDL_GPUShaderFormat ShaderFormats =
        SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_DXIL
        | SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV
        | SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_MSL;

    // SDL_WasInit answers for every subsystem when asked about none.
    private const SDL_InitFlags EverySubsystem = default;

    private const string UnnamedDevice = "unnamed";

    private SDL_GPUDevice* _device;

    /// <summary>Starts SDL and creates the GPU device, with no window.</summary>
    /// <param name="gpuDriver">
    /// SDL's name of the GPU backend to use (direct3d12, vulkan, metal), or null for the one SDL picks: the
    /// one its SDL_GPU_DRIVER environment variable names, or else the first that works here.
    /// </param>
    /// <exception cref="PlatformException">SDL could not start or could not create a GPU device.</exception>
    public App(string? gpuDriver = null)
    {
        // Dispose shuts all of SDL down, so a second App would lose SDL when the first is disposed.
        if (SDL_WasInit(EverySubsystem) != default)
        {
            throw new InvalidOperationException(
                "SDL is already running in this process: only one App may exist at a time. Dispose the other first.");
        }

        // A GPU device needs SDL's video subsystem even with no window (SDL_GPUSelectBackend). With no window,
        // SDL's offscreen video driver is enough, and unlike the system's it needs no display (a build server
        // has none). macOS is the exception: Metal draws only through the Cocoa driver (METAL_PrepareDriver),
        // which exists only there and only on the main thread, so it is tried first. A driver named in SDL's
        // SDL_VIDEODRIVER environment variable wins over this.
        SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "cocoa,offscreen"u8);
        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO))
        {
            throw ShutDownAfter("SDL could not start its video subsystem");
        }

        // SDL takes the driver from its hint, which its environment variable fills, before the name passed to
        // it. Only an overriding hint puts the caller's choice first.
        if (gpuDriver is not null)
        {
            SDL_SetHintWithPriority(SDL_HINT_GPU_DRIVER, gpuDriver, SDL_HintPriority.SDL_HINT_OVERRIDE);
        }

        _device = SDL_CreateGPUDevice(ShaderFormats, debug_mode: false, name: (byte*)null);
        if (_device is null)
        {
            throw ShutDownAfter("SDL could not create a GPU device");
        }

        GpuBackend = SDL_GetGPUDeviceDriver(_device) ?? throw ShutDownAfter("SDL did not name the GPU backend");

        // SDL calls every device property optional, and this one is only ever shown to a person.
        GpuDevice =
            SDL_GetStringProperty(SDL_GetGPUDeviceProperties(_device), SDL_PROP_GPU_DEVICE_NAME_STRING, default_value: default)
            ?? UnnamedDevice;
    }

    /// <summary>
    /// The SDL this process loaded, as "major.minor.micro (revision)", for reports. It can be read with no
    /// App: a report of why SDL could not start still says which SDL it was.
    /// </summary>
    public static string SdlVersion
    {
        get
        {
            var version = SDL_GetVersion();
            return $"{SDL_VERSIONNUM_MAJOR(version)}.{SDL_VERSIONNUM_MINOR(version)}.{SDL_VERSIONNUM_MICRO(version)} ({SDL_GetRevision()})";
        }
    }

    /// <summary>SDL's name for the GPU backend the device runs on: direct3d12, vulkan or metal.</summary>
    public string GpuBackend { get; }

    /// <summary>The name the driver gives the device, for reports only: its form differs by driver.</summary>
    public string GpuDevice { get; }

    // For Economicon.Render alone (InternalsVisibleTo in the project file): drawing needs the device, and no
    // SDL type may show in a public signature.
    internal SDL_GPUDevice* Device => _device is not null ? _device : throw new ObjectDisposedException(nameof(App));

    /// <summary>Releases the GPU device and shuts SDL down.</summary>
    public void Dispose()
    {
        // Only once: by a second call SDL may belong to a later App.
        if (_device is not null)
        {
            ShutDown();
        }
    }

    private PlatformException ShutDownAfter(string failure)
    {
        // Read first: shutting SDL down clears its error text.
        var error = SDL_GetError();
        ShutDown();
        return new PlatformException($"{failure}: {error}");
    }

    private void ShutDown()
    {
        if (_device is not null)
        {
            SDL_DestroyGPUDevice(_device);
            _device = null;
        }

        SDL_Quit();
    }
}
