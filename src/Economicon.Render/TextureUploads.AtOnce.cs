// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

internal sealed unsafe partial class TextureUploads
{
    /// <summary>
    /// Carries a texture to the GPU here and now, on the calling thread, rather than over the frames after it
    /// was made: for a picture every frame draws from, which has to be there before the first one. A sprite
    /// of a texture that has not reached the GPU is skipped, so a texture carried over frames is missing from
    /// the first pictures a window shows (work/even-frames/goal.md, <i>Opening a window does not stutter</i>).
    /// </summary>
    /// <remarks>
    /// Never on the frame path: it blocks until the GPU has run the copy, and it stages the whole texture at
    /// once rather than in the per-frame share the upload thread spreads a texture over
    /// (<see cref="Add(Texture, bool)"/>). For the renderer's own small pictures, at startup.
    /// </remarks>
    /// <exception cref="PlatformException">SDL could not stage or copy the pixels.</exception>
    internal void CarryAtOnce(Texture texture)
    {
        var bytes = texture.Height * texture.BytesPerRow;
        texture.QueuedToUpload();
        var staging = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            size = (uint)bytes,
        };
        var buffer = SDL_CreateGPUTransferBuffer(_app.Device, &staging);
        if (buffer is null)
        {
            throw GpuCommands.Failure(
                $"create a staging block of {bytes} bytes for a texture carried at once");
        }

        try
        {
            StageTheWholeTexture(texture, buffer, bytes);
            CopyItAndWait(texture, buffer);
        }
        finally
        {
            SDL_ReleaseGPUTransferBuffer(_app.Device, buffer);
        }

        texture.RowsUploaded(texture.Height);
    }

    // Named apart from the upload thread's own Stage loop, which this never touches: the texture was
    // never put in its queue, so nothing else is reading these pixels.
    private void StageTheWholeTexture(Texture texture, SDL_GPUTransferBuffer* buffer, int bytes)
    {
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, buffer, cycle: false);
        if (mapped == 0)
        {
            throw GpuCommands.Failure(
                $"map a staging block for the {texture.Width} by {texture.Height} texture carried at once");
        }

        _ = texture.StageNextRows(new Span<byte>((void*)mapped, bytes), texture.Height);
        SDL_UnmapGPUTransferBuffer(_app.Device, buffer);
    }

    private void CopyItAndWait(Texture texture, SDL_GPUTransferBuffer* buffer)
    {
        var commands = GpuCommands.Acquire(_app);
        var copy = SDL_BeginGPUCopyPass(commands);
        if (copy is null)
        {
            throw GpuCommands.Failure("begin the copy pass for a texture carried at once");
        }

        var source = new SDL_GPUTextureTransferInfo { transfer_buffer = buffer };
        var destination = new SDL_GPUTextureRegion
        {
            texture = texture.Handle,
            w = (uint)texture.Width,
            h = (uint)texture.Height,
            d = 1,
        };
        SDL_UploadToGPUTexture(copy, &source, &destination, cycle: false);
        SDL_EndGPUCopyPass(copy);
        GpuCommands.WaitForAndRelease(
            _app,
            GpuCommands.SubmitWithFence(commands, "the copy of a texture carried at once"),
            "the copy of a texture carried at once");
    }
}
