// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Diagnostics;
using Economicon.Platform;
using NUnit.Framework;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render.Tests;

[NonParallelizable]
public unsafe class FenceHandoffTests
{
    private const int Count = 96;

    [Test]
    [Category("Slow")]
    public void Watcher_DrainsInOrder_AfterSourceRelease()
    {
        using var app = new App(createGpuDevice: false);
        var device = SDL_CreateGPUDevice(SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_DXIL
            | SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV
            | SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_MSL, false, (byte*)null);
        if (device is null)
        {
            throw GpuCommands.Failure("create probe device");
        }

        try
        {
            Probe(device);
        }
        finally
        {
            SDL_DestroyGPUDevice(device);
        }
    }

    private static void Probe(SDL_GPUDevice* device)
    {
        var downloads = new nint[Count];
        try
        {
            Compare(device, downloads);
        }
        finally
        {
            foreach (var download in downloads)
            {
                SDL_ReleaseGPUTransferBuffer(device, (SDL_GPUTransferBuffer*)download);
            }
        }
    }

    private static void Compare(SDL_GPUDevice* device, nint[] downloads)
    {
        using var pending = new BlockingCollection<int>();
        var fences = new nint[Count];
        var observed = new long[Count];
        var reference = new long[Count];
        var order = new List<int>();
        var watcher = new Thread(() =>
        {
            foreach (var index in pending.GetConsumingEnumerable())
            {
                observed[index] = Observe(device, fences[index]);
                if (observed[index] == 0)
                {
                    return;
                }

                order.Add(index);
            }
        });

        watcher.Start();
        try
        {
            for (var i = 0; i < Count; i++)
            {
                downloads[i] = (nint)Transfer(device, SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD);
                fences[i] = Submit(device, downloads[i], i + 1);
                pending.Add(i);
                // Compare first observations of the same signal. Leave two more submissions
                // free to race the watcher in each group, and drain the last group at shutdown.
                if (i % 3 == 0)
                {
                    reference[i] = Observe(device, fences[i]);
                    Assert.That(reference[i], Is.Positive);
                }
            }
        }
        finally
        {
            pending.CompleteAdding();
            watcher.Join();
            foreach (var fence in fences)
            {
                if (fence != 0)
                {
                    SDL_ReleaseGPUFence(device, (SDL_GPUFence*)fence);
                }
            }
        }

        Assert.That(order, Is.EqualTo(Enumerable.Range(0, Count)));
        Assert.That(observed, Is.Ordered);
        for (var i = 0; i < Count; i++)
        {
            var download = (SDL_GPUTransferBuffer*)downloads[i];
            var data = (int*)SDL_MapGPUTransferBuffer(device, download, false);
            if (data is null)
            {
                throw GpuCommands.Failure("map probe result");
            }

            var value = *data;
            SDL_UnmapGPUTransferBuffer(device, download);
            Assert.That(value, Is.EqualTo(i + 1));
        }

        var delays = Enumerable.Range(0, Count).Where(i => reference[i] != 0)
            .Select(i => Stopwatch.GetElapsedTime(reference[i], observed[i]).TotalMicroseconds).Order().ToArray();
        TestContext.Out.WriteLine($"{SDL_GetGPUDeviceDriver(device)} watcher minus polling (us) median {delays[delays.Length / 2]}, maximum {delays[^1]}");
    }

    private static long Observe(SDL_GPUDevice* device, nint fence)
    {
        var start = Stopwatch.GetTimestamp();
        while (!SDL_QueryGPUFence(device, (SDL_GPUFence*)fence))
        {
            if (Stopwatch.GetElapsedTime(start).TotalSeconds > 10)
            {
                return 0;
            }

            Thread.SpinWait(32);
        }

        return Stopwatch.GetTimestamp();
    }

    private static SDL_GPUTransferBuffer* Transfer(SDL_GPUDevice* device, SDL_GPUTransferBufferUsage usage)
    {
        var info = new SDL_GPUTransferBufferCreateInfo { usage = usage, size = sizeof(int) };
        var transfer = SDL_CreateGPUTransferBuffer(device, &info);
        return transfer is null ? throw GpuCommands.Failure("create probe transfer") : transfer;
    }

    private static nint Submit(SDL_GPUDevice* device, nint download, int value)
    {
        var upload = Transfer(device, SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD);
        var info = new SDL_GPUBufferCreateInfo
        {
            usage = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX,
            size = sizeof(int),
        };
        var buffer = SDL_CreateGPUBuffer(device, &info);
        try
        {
            var data = (int*)SDL_MapGPUTransferBuffer(device, upload, false);
            if (data is null || buffer is null)
            {
                throw GpuCommands.Failure("prepare probe upload");
            }

            *data = value;
            SDL_UnmapGPUTransferBuffer(device, upload);
            var commands = GpuCommands.Acquire(device);
            var copy = SDL_BeginGPUCopyPass(commands);
            var source = new SDL_GPUTransferBufferLocation { transfer_buffer = upload };
            var region = new SDL_GPUBufferRegion { buffer = buffer, size = sizeof(int) };
            var destination = new SDL_GPUTransferBufferLocation { transfer_buffer = (SDL_GPUTransferBuffer*)download };
            SDL_UploadToGPUBuffer(copy, &source, &region, false);
            SDL_DownloadFromGPUBuffer(copy, &region, &destination);
            SDL_EndGPUCopyPass(copy);
            return (nint)GpuCommands.SubmitWithFence(commands, "probe");
        }
        finally
        {
            SDL_ReleaseGPUBuffer(device, buffer);
            SDL_ReleaseGPUTransferBuffer(device, upload);
        }
    }
}
