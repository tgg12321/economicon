// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host;

/// <summary>One recording as an encoder needs it: where to, how big, how fast and in how many bits.</summary>
internal sealed record RecordingPlan(
    string Path, int Width, int Height, long FramesAskedFor, RecordingSettings Settings)
{
    private const double BitsAPixelAtQualityZero = 0.02;
    private const double QualityThatDoublesTheBits = 25;
    private const double UsualPicturesPerSecond = 30;
    private const double ShareOfTheLimitForPictures = 0.90;
    private const double TimesTheAverageWhenTheLengthIsKnown = 1.1;
    private const double TimesTheAverageOtherwise = 3;
    private const int BytesOfTheIndexAPicture = 32;
    private const int BytesOfAnEmptyVideo = 16 * 1024;
    private const int FewestBitsPerSecond = 64_000;
    private const int MostBitsPerSecond = 240_000_000;

    internal int Rate => Settings.PicturesPerSecond;

    internal long LargestFileBytes => (long)Settings.LargestFileMegabytes * RecordingSettings.BytesPerMegabyte;

    /// <summary>More pictures a second look more like each other, so bits grow with the root of the rate.</summary>
    internal int BitsPerSecond
    {
        get
        {
            var bitsAPixel = BitsAPixelAtQualityZero * Math.Pow(2, Settings.Quality / QualityThatDoublesTheBits);
            var bits = bitsAPixel * Width * Height * Math.Sqrt(Rate * UsualPicturesPerSecond);
            if (LargestFileBytes > 0 && FramesAskedFor > 0)
            {
                var seconds = (double)FramesAskedFor / Rate;
                bits = Math.Min(bits, LargestFileBytes * 8 * ShareOfTheLimitForPictures / seconds);
            }

            return (int)Math.Clamp(bits, FewestBitsPerSecond, MostBitsPerSecond);
        }
    }

    /// <summary>
    /// The bytes that may still come for the pictures given. One the encoder has not reported may take as much as
    /// its raw picture; the newest, which is held back, is taken to be like those before it.
    /// </summary>
    internal long MostThatMayFollow(long given, long reported, long written)
    {
        var average = Math.Max(written / Math.Max(reported, 1), BitsPerSecond / 8 / Rate);
        var margin = FramesAskedFor > 0 ? TimesTheAverageWhenTheLengthIsKnown : TimesTheAverageOtherwise;
        var unreported = given - reported;
        var pictures = unreported > 1
            ? unreported * Nv12Picture.BytesOf(Width, Height)
            : (long)(unreported * average * margin);
        return pictures + (given * BytesOfTheIndexAPicture) + BytesOfAnEmptyVideo;
    }

    internal int KeyframeEvery => Settings.KeyframeSeconds * Rate;

    /// <summary>H.264 halves colour across and down, so a video's sides are even.</summary>
    internal static RecordingPlan For(
        string path, RecordingSettings settings, (int Width, int Height) picture, long framesAskedFor)
    {
        var (width, height) = (settings.Width, settings.Height) switch
        {
            (0, 0) => picture,
            (var wide, 0) => (wide, (int)Math.Round((double)wide * picture.Height / picture.Width)),
            (0, var high) => ((int)Math.Round((double)high * picture.Width / picture.Height), high),
            var both => both,
        };
        return new RecordingPlan(
            System.IO.Path.GetFullPath(path), EvenSide(width), EvenSide(height), framesAskedFor, settings);
    }

    private static int EvenSide(int side) =>
        Math.Clamp(side, RecordingSettings.SmallestSide, RecordingSettings.LargestSide) & ~1;
}
