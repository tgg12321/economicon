// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    internal delegate bool FenceQuery(SDL_GPUDevice* device, SDL_GPUFence* fence);

    internal FenceQuery QueryFence { get; set; } = static (device, fence) => SDL_QueryGPUFence(device, fence);

    // Signalled before the first frame and held until shutdown. SDL has no call that tells a lost device, but
    // on one every fence reads as unfinished, this one too.
    private SDL_GPUFence* _longFinished;

    private bool IsLost => !QueryFence(_app.Device, _longFinished);

    private bool IsFinished(SDL_GPUFence* fence) => QueryFence(_app.Device, fence) || IsLost;

    private void KeepAFinishedFence()
    {
        var fence = GpuCommands.SubmitWithFence(GpuCommands.Acquire(_app), "an empty command buffer");
        if (!SDL_WaitForGPUFences(_app.Device, wait_all: true, &fence, 1))
        {
            throw GpuCommands.Failure("wait for the GPU to finish an empty command buffer");
        }

        _longFinished = fence;
    }

    private void ThrowIfTheDeviceIsLost()
    {
        if (IsLost)
        {
            throw new PlatformException(
                "The graphics device was lost: its driver stopped, was replaced or reset. Drawing needs a new App and renderer.");
        }
    }
}
