// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Microsoft.Extensions.Logging;

namespace Mercator.Host;

/// <summary>Opens the encoder a recording asked for, or the next one that works here.</summary>
internal static class VideoEncoders
{
    internal static VideoEncoder Open(RecordingPlan plan, JsonLinesLogger logger)
    {
        VideoEncoder.TryThePath(plan);
        var first = plan.Settings.Encoder == RecordingEncoder.Automatic
            ? RecordingEncoder.GraphicsCard
            : plan.Settings.Encoder;
        for (var kind = first; kind < RecordingEncoder.Pictures; kind++)
        {
            try
            {
                return Open(kind, plan);
            }
            catch (Exception none) when (none is IOException or DllNotFoundException or EntryPointNotFoundException)
            {
                logger.Write(LogLevel.Information, "No recording by {Encoder}: {Reason}", kind.ToString(), none.Message);
            }
        }

        VideoEncoder.ForgetThePath(plan);
        return new NumberedPictures(plan);
    }

    private static VideoEncoder Open(RecordingEncoder kind, RecordingPlan plan)
    {
        if (kind == RecordingEncoder.Ffmpeg)
        {
            return new FfmpegVideoEncoder(plan);
        }

        return OperatingSystem.IsWindows()
            ? new WindowsVideoEncoder(plan, onTheGraphicsCard: kind == RecordingEncoder.GraphicsCard)
            : throw new IOException("Only Windows has a video encoder of its own.");
    }
}
