// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host;

/// <summary>
/// Writes one recording under another name and gives it its own only when it is whole. Pictures come from one
/// thread at a time, numbered from 0 with gaps where one was left out.
/// </summary>
internal abstract class VideoEncoder(RecordingPlan plan) : IDisposable
{
    protected const string UnfinishedEnding = ".part";

    protected RecordingPlan Plan { get; } = plan;

    internal abstract string Name { get; }

    internal virtual string? Message => null;

    /// <summary>Where the recording is once <see cref="Keep"/> has run.</summary>
    internal virtual string KeptAt => Plan.Path;

    internal virtual string Unfinished => Plan.Path + UnfinishedEnding;

    /// <summary>The bytes written, and those that may still follow for the pictures already handed over.</summary>
    internal abstract (long Written, long MayFollow) Bytes { get; }

    internal abstract void Write(ReadOnlySpan<byte> rgba, long number);

    /// <summary>Writes everything that is left and closes the file, which then plays up to <paramref name="end"/>.</summary>
    internal abstract void Finish(long end);

    internal virtual void Keep() => File.Move(Unfinished, KeptAt, overwrite: true);

    internal virtual void Abandon()
    {
        Dispose();
        File.Delete(Unfinished);
    }

    public abstract void Dispose();

    /// <summary>Fails here, before any encoder is asked, where the file could not be written.</summary>
    internal static void TryThePath(RecordingPlan plan)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(plan.Path)!);
        if (Directory.Exists(plan.Path))
        {
            throw new IOException($"{plan.Path} is a folder, so no video can be written there.");
        }

        using var unfinished = new FileStream(plan.Path + UnfinishedEnding, FileMode.Create, FileAccess.Write);
    }

    internal static void ForgetThePath(RecordingPlan plan) => File.Delete(plan.Path + UnfinishedEnding);
}
