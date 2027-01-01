// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>
/// The command-buffer calls the renderer and its targets both make: a buffer is acquired, filled with passes,
/// handed to the GPU with a fence, and waited on where the work has to be finished before it can be read.
/// </summary>
internal static unsafe class GpuCommands
{
    internal static SDL_GPUShader* CreateShader(
        App app, string name, SDL_GPUShaderStage stage, uint samplers, uint uniformBuffers,
        uint storageBuffers = 0, ShaderCode? supplied = null, uint storageTextures = 0)
    {
        var form = ShaderForm.Of(app.DeviceBackend)!;
        var code = supplied?.Bytes ?? CompiledShader.Load(name, app.DeviceBackend);
        fixed (byte* codeStart = code)
        fixed (byte* entryPoint = Encoding.UTF8.GetBytes(form.EntryPoint + '\0'))
        {
            var shader = new SDL_GPUShaderCreateInfo
            {
                code = codeStart,
                code_size = (nuint)code.Length,
                entrypoint = entryPoint,
                format = form.Format,
                stage = stage,
                num_samplers = samplers,
                num_uniform_buffers = uniformBuffers,
                num_storage_buffers = storageBuffers,
                num_storage_textures = storageTextures,
            };
            var created = SDL_CreateGPUShader(app.Device, &shader);
            return created is not null ? created : throw GpuCommands.Failure($"create the shader {name}");
        }
    }

    internal static SDL_GPUCommandBuffer* Acquire(App app) => Acquire(app.Device);

    internal static void WaitForAndRelease(App app, SDL_GPUFence* fence, string what) =>
        WaitForAndRelease(app.Device, fence, what);

    /// <summary>A command buffer of the device, to be filled and submitted on this thread (SDL_gpu's rule).</summary>
    internal static SDL_GPUCommandBuffer* Acquire(SDL_GPUDevice* device)
    {
        var commands = SDL_AcquireGPUCommandBuffer(device);
        return commands is not null ? commands : throw Failure("acquire a command buffer");
    }

    /// <summary>Hands the commands to the GPU with a fence that signals when the GPU has finished them.</summary>
    internal static SDL_GPUFence* SubmitWithFence(SDL_GPUCommandBuffer* commands, string what)
    {
        var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(commands);
        return fence is not null ? fence : throw Failure($"submit {what}");
    }

    /// <summary>Waits for the fence to signal and releases it, whether the wait succeeded or not.</summary>
    internal static void WaitForAndRelease(SDL_GPUDevice* device, SDL_GPUFence* fence, string what)
    {
        var finished = SDL_WaitForGPUFences(device, wait_all: true, &fence, 1);
        SDL_ReleaseGPUFence(device, fence);
        if (!finished)
        {
            throw Failure($"wait for the GPU to finish {what}");
        }
    }

    /// <summary>SDL's own words on why a call failed, with what was being attempted.</summary>
    internal static PlatformException Failure(string action) => new($"SDL could not {action}: {SDL_GetError()}");
}
