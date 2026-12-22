// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleScene.Run;

/// <summary>
/// Runs the sample and writes one line of JSON saying what it drew. It owns its main thread, which a test
/// does not (macOS creates a GPU device only there), so this is what shows the sample really renders.
/// <c>dotnet run -c Release --project samples/SampleScene.Run</c>.
/// </summary>
internal static class Program
{
    /// <summary>How many frames a run draws before it reports.</summary>
    public const int Frames = 4;

    /// <summary>How long a run waits for the figures' picture to reach the GPU before it gives up.</summary>
    public static TimeSpan LongestUploadWait => TimeSpan.FromSeconds(30);

    /// <summary>Zero when the run drew every figure and the tick, one when it drew less, two when given arguments.</summary>
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Length != 0)
        {
            Console.Error.WriteLine($"Usage: SampleScene.Run (no arguments). Got: {string.Join(' ', args)}");
            return 2;
        }

        var report = SampleSceneRun.Draw(Frames, LongestUploadWait);
        Console.Out.WriteLine(report.ToJson());
        // The glyphs of the tick are sprites too, so the figures are a floor and not the whole count.
        return report.SpritesDrawn >= SampleBasePack.SampleSceneModule.DefaultFigures
            && report.GlyphsDrawn > 0
            && report.GlyphsPending == 0
            ? 0
            : 1;
    }
}
