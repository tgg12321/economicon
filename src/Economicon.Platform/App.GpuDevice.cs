// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// The App's GPU device: which driver it is created on, the fallback to the next driver when one will not
/// give a device, and the record of every driver tried (work/gpu-driver-choice/goal.md).
/// </summary>
public sealed unsafe partial class App
{
    // The forms the engine's shaders are compiled to, one per backend: SDL offers a backend only when the
    // app says it can supply that backend's shader format.
    private const SDL_GPUShaderFormat ShaderFormats =
        SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_DXIL
        | SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV
        | SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_MSL;

    /// <summary>
    /// The hint that turns the GPU driver's own account of itself on: set it to "1", as a hint or as an
    /// environment variable of the same name, and the device is created in SDL's debug mode and every message
    /// SDL's driver writes goes to standard error. It is off by default because a debug-mode device validates
    /// every call and so costs frame time, which a measured run must not pay.
    /// </summary>
    public const string DriverDiagnosticsHint = "ECONOMICON_GPU_DIAGNOSTICS";

    private const string UnnamedDevice = "unnamed";

    // SDL fills its GPU driver hint from the environment variable of the same name.
    private const string GpuDriverVariable = "SDL_GPU_DRIVER";

    private (string Backend, string Device, bool Diagnostics, GpuStart Start) CreateDevice(
        string? gpuDriver,
        string? chosenGpuDriver,
        ImmutableArray<string?>? gpuDriverOrder)
    {
        var diagnostics = TurnDriverDiagnosticsOn();

        // A driver named outright is the one measured or nothing: a benchmark that quietly moved to another
        // backend would measure the wrong one (questions.md A1).
        if (gpuDriver is not null)
        {
            if (AskSdlForADevice(gpuDriver, diagnostics) is not null)
            {
                throw ShutDownAfter("SDL could not create a GPU device");
            }

            return Describe(diagnostics, [new GpuDriverAttempt(gpuDriver, null)], askedForByTheEnvironment: false);
        }

        // An order given outright is a test standing a failing driver in the walk, and answers for where the
        // drivers came from itself.
        var fromTheEnvironment = gpuDriverOrder is null ? DriverFromTheEnvironment() : null;
        var order = gpuDriverOrder
            ?? GpuStart.OrderFor(fromTheEnvironment, chosenGpuDriver, GpuStart.OrderOnThisSystem);

        var tried = GpuStart.Walk(order, driver => AskSdlForADevice(driver, diagnostics));
        if (tried[^1].Failure is not null)
        {
            // Every reason is already in hand, so this failure says more than SDL's last error on its own.
            ShutDown();
            throw new PlatformException(GpuStart.NoDriverStarted(tried));
        }

        return Describe(diagnostics, tried, fromTheEnvironment is not null);
    }

    // SDL says nothing about a driver that is failing unless it is asked to: the formatted result of a failed
    // allocation and the Direct3D debug layer's own messages are written only by a device in debug mode, and
    // only at a priority above the GPU category's default.
    private static bool TurnDriverDiagnosticsOn()
    {
        var diagnostics = SDL_GetHintBoolean(DriverDiagnosticsHint, default_value: false);
        if (diagnostics)
        {
            SDL_SetLogPriority(SDL_LogCategory.SDL_LOG_CATEGORY_GPU, SDL_LogPriority.SDL_LOG_PRIORITY_VERBOSE);
            SDL_SetLogOutputFunction(&WriteDriverMessage, IntPtr.Zero);
        }

        return diagnostics;
    }

    // Asks SDL for a device on one driver, or on the one SDL picks where the name is null, and gives back the
    // reason SDL would not, or null once the device is this App's.
    private string? AskSdlForADevice(string? driver, bool diagnostics)
    {
        // SDL takes the driver from its hint, which its environment variable fills, before the name passed to
        // it. Only an overriding hint puts the engine's choice first.
        if (driver is not null)
        {
            SDL_SetHintWithPriority(SDL_HINT_GPU_DRIVER, driver, SDL_HintPriority.SDL_HINT_OVERRIDE);
        }
        else
        {
            // A driver named for an earlier try must not stand for this one: reset, the hint is back to what
            // SDL's environment variable says, so SDL's own pick is SDL's own again.
            SDL_ResetHint(SDL_HINT_GPU_DRIVER);
        }

        _device = SDL_CreateGPUDevice(ShaderFormats, debug_mode: diagnostics, name: (byte*)null);
        return _device is null ? SDL_GetError() : null;
    }

    // SDL reads its hints from its own copy of the process's environment, not from .NET's.
    private static string? DriverFromTheEnvironment() =>
        SDL_GetEnvironmentVariable(SDL_GetEnvironment(), GpuDriverVariable);

    private (string Backend, string Device, bool Diagnostics, GpuStart Start) Describe(
        bool diagnostics,
        ImmutableArray<GpuDriverAttempt> tried,
        bool askedForByTheEnvironment)
    {
        var backend = SDL_GetGPUDeviceDriver(_device) ?? throw ShutDownAfter("SDL did not name the GPU backend");

        // SDL calls every device property optional, and this one is only ever shown to a person.
        var device =
            SDL_GetStringProperty(SDL_GetGPUDeviceProperties(_device), SDL_PROP_GPU_DEVICE_NAME_STRING, default_value: default)
            ?? UnnamedDevice;

        return (backend, device, diagnostics, new GpuStart(tried, backend, askedForByTheEnvironment));
    }

    // Standard error rather than the structured log: these messages arrive while a driver is failing, and a
    // run the driver then kills has to leave them behind. SDL calls this from whichever thread was drawing.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void WriteDriverMessage(IntPtr userdata, int category, SDL_LogPriority priority, byte* message)
    {
        Console.Error.WriteLine($"SDL {priority} in category {category}: {Marshal.PtrToStringUTF8((IntPtr)message)}");
        Console.Error.Flush();
    }
}
