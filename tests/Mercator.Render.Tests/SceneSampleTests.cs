// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using static SDL.SDL_GPUSampleCount;

namespace Mercator.Render.Tests;

[NonParallelizable]
public class SceneSampleTests
{
    private const int Side = 64;
    private static readonly Rgba Black = new(0, 0, 0, 255);
    private static readonly Rgba White = BrightStage.White;
    private static readonly Rgba Grey = new(128, 128, 128, 255);
    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private Mesh _triangle;

    [OneTimeSetUp]
    public void Start()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _renderer = new Renderer(_app, new RendererSettings(2, 8, 65536) { SamplesPerPixel = 1 }, _log);
        _target = _renderer.CreateOffscreenTarget(Side, Side);
        _triangle = Upload([new(0, 0, 0), new(Side, 0, 0), new(0, Side / 2, 0)], [0, 1, 2]);
    }

    [OneTimeTearDown]
    public void Stop()
    {
        _triangle?.Dispose();
        _target?.Dispose();
        _renderer?.Dispose();
        _log?.Dispose();
        _app?.Dispose();
    }

    private Mesh Upload(Vector3[] points, uint[] indices)
    {
        var mesh = _renderer.CreateMesh(points.Length, indices.Length);
        mesh.UpdateAsync(points, new Vector3[points.Length], new Vector2[points.Length], indices).GetAwaiter().GetResult();
        for (var frame = 0; frame < 64 && !mesh.IsReady; frame++)
        {
            Assert.That(_renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10)), Is.True);
            _renderer.BeginFrame(_target, Black, 1);
            _renderer.EndFrame();
            _renderer.WaitForSubmittedFrames();
        }

        Assert.That(mesh.IsReady, Is.True);
        return mesh;
    }

    [Test]
    public void Samples_RequireSupportForBothColoursAndDepth()
    {
        Assert.That(new RendererSettings(2, 8, 65536).SamplesPerPixel, Is.EqualTo(4));
        foreach (var limited in new[] { OffscreenTarget.Format, SceneDepth.Precise, SceneColour.Light })
        {
            var chosen = Renderer.ChooseSamples(8, SceneDepth.Precise, SceneColour.Light,
                (format, count) => format != limited || count == SDL_GPU_SAMPLECOUNT_2);
            Assert.That(chosen, Is.EqualTo(SDL_GPU_SAMPLECOUNT_2));
        }

        Assert.That(Renderer.ChooseSamples(8, SceneDepth.Everywhere, null, static (_, _) => false),
            Is.EqualTo(SDL_GPU_SAMPLECOUNT_1));
        Assert.That(Renderer.ChooseSamples(8, SceneDepth.Everywhere, null, static (_, count) => count != SDL_GPU_SAMPLECOUNT_8),
            Is.EqualTo(SDL_GPU_SAMPLECOUNT_4));
    }

    [Test]
    public void Changes_RequireAValidCountAndAFinishedFrame()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _renderer.SetSamplesPerPixel(3));
        _renderer.BeginFrame(_target, Black, 1);
        Assert.Throws<InvalidOperationException>(() => _renderer.SetSamplesPerPixel(1));
        _renderer.EndFrame();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TiltedEdge_ChangingSamplesBackRestoresEveryByte(bool bright)
    {
        _renderer.SetSamplesPerPixel(1);
        var single = Draw(_triangle, bright);
        var full = bright ? (byte)255 : Grey.Red;
        var expected = new byte[single.Length];
        for (var y = 0; y < Side; y++)
        {
            for (var x = 0; x < Side; x++)
            {
                var offset = (y * Side + x) * 4;
                expected.AsSpan(offset, 3).Fill(x + (2 * y) + 1 < Side ? full : (byte)0);
                expected[offset + 3] = 255;
            }
        }

        Assert.That(single, Is.EqualTo(expected));
        _renderer.SetSamplesPerPixel(4);
        Assert.That(_renderer.SamplesPerPixel, Is.EqualTo(4));
        var smooth = Draw(_triangle, bright);
        var levels = Levels(smooth);
        Assert.That(levels.Count(v => v > 0 && v < full), Is.GreaterThanOrEqualTo(2));
        _renderer.SetSamplesPerPixel(1);
        Assert.That(Draw(_triangle, bright), Is.EqualTo(single));
    }

    [Test]
    public void Disc_AtAThousandTimesWhite_HasEvenQuarterSteps()
    {
        using var disc = Disc();
        var pixels = DrawDiscs(disc, [new(White, MeshMaterial.MostGlow, Middle, 25)], Black, samples: 4);
        BrightStage.Save(_target, "bright-disc.png");
        var levels = Levels(pixels);
        Assert.That(levels, Has.Length.EqualTo(5));
        for (var i = 0; i < levels.Length; i++)
        {
            Assert.That(levels[i], Is.EqualTo(255 * i / 4f).Within(1));
        }
    }

    private static readonly Rgba Night = new(6, 10, 22, 255);
    private static readonly Rgba Dusk = new(50, 60, 90, 255);
    private static readonly Rgba Orange = new(255, 120, 40, 255);
    private static readonly Rgba Blue = new(40, 90, 255, 255);
    private static readonly Vector2 Middle = new(32, 32);

    // Where both Direct3D and Vulkan take the four samples of a pixel, from its middle.
    private static readonly Vector2[] FourSamples =
        [new(-0.125f, -0.375f), new(0.375f, -0.125f), new(-0.375f, 0.125f), new(0.125f, 0.375f)];

    private sealed record Light(Rgba Colour, float Glow, Vector2 At, float Radius);

    private static IEnumerable<TestCaseData> BrightThings =>
    [
        Case("white", Night, new Light(White, 1000, Middle, 25)),
        Case("a star smaller than a pixel", Night, new Light(White, 1000, Middle, 0.5f)),
        Case("orange", Night, new Light(Orange, 8, Middle, 25)),
        Case("small and blue", Night, new Light(Blue, 3, Middle, 7.5f)),
        Case("no brighter than white", Night, new Light(new Rgba(200, 180, 160, 255), 1, Middle, 25)),
        Case("orange at dusk", Dusk, new Light(Orange, 8, Middle, 25)),
        Case("several lights in one pixel", Dusk, [.. Enumerable.Range(0, 24).Select(static at => new Light(
            (at % 3) switch { 0 => Orange, 1 => Blue, _ => White }, 2 + at, new(20 + (at * 1.1f), 30 + (at % 5 * 0.7f)), 1.3f))]),
    ];

    private static TestCaseData Case(string name, Rgba behind, params Light[] lights) =>
        new TestCaseData(behind, lights).SetArgDisplayNames(name);

    [TestCaseSource(nameof(BrightThings))]
    public void BrightOutlines_ShowTheMeanOfWhatEachSampleShows(Rgba behind, object lights)
    {
        using var disc = Disc();
        var smooth = DrawDiscs(disc, (Light[])lights, behind, samples: 4);
        var sum = new int[smooth.Length];
        foreach (var sample in FourSamples)
        {
            var single = DrawDiscs(disc, [.. ((Light[])lights).Select(light => light with { At = light.At - sample })], behind, samples: 1);
            for (var i = 0; i < sum.Length; i++)
            {
                sum[i] += single[i];
            }
        }

        Assert.That(smooth.Distinct().Count(), Is.GreaterThan(4));
        Assert.That(smooth.Zip(sum, static (shown, four) => Math.Abs(shown - (four / 4f))).Max(), Is.LessThanOrEqualTo(1));
    }

    private Mesh Disc()
    {
        const int sides = 128;
        var points = new Vector3[sides + 1];
        var indices = new uint[sides * 3];
        for (var i = 0; i < sides; i++)
        {
            var (y, x) = MathF.SinCos(i * MathF.Tau / sides);
            points[i + 1] = new Vector3(x, y, 0);
            indices[i * 3 + 1] = (uint)i + 1;
            indices[i * 3 + 2] = (uint)((i + 1) % sides) + 1;
        }

        return Upload(points, indices);
    }

    private byte[] DrawDiscs(Mesh disc, Light[] lights, Rgba behind, int samples)
    {
        _renderer.SetSamplesPerPixel(samples);
        _renderer.BeginFrame(_target, behind, 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Side, Side));
        _renderer.UseBrightScene(BrightStage.Look with { BloomStrength = 0 });
        for (var i = 0; i < lights.Length; i++)
        {
            var light = lights[i];
            var where = Matrix4x4.CreateScale(light.Radius, light.Radius, 1)
                * Matrix4x4.CreateTranslation(light.At.X, light.At.Y, 0.25f + (i * 0.02f));
            _renderer.DrawMesh(disc, new MeshMaterial(light.Colour) { Glow = light.Glow }, where, White);
        }

        _renderer.EndFrame();
        return BrightStage.Read(_target);
    }

    private static byte[] Levels(byte[] pixels)
    {
        var levels = pixels.Where((_, i) => i % 4 == 0).Distinct().Order().ToArray();
        TestContext.Out.WriteLine(string.Join(" ", levels));
        return levels;
    }

    private byte[] Draw(Mesh mesh, bool bright)
    {
        _renderer.BeginFrame(_target, Black, 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Side, Side));
        if (bright)
        {
            _renderer.UseBrightScene(BrightStage.Look with { BloomStrength = 0 });
        }

        var paint = bright ? new MeshMaterial(White) { Glow = MeshMaterial.MostGlow } : new MeshMaterial(Grey);
        _renderer.DrawMesh(mesh, paint, Matrix4x4.CreateTranslation(0, 0, 0.25f), White);
        var report = _renderer.EndFrame();
        Assert.That(report.SamplesPerPixel, Is.EqualTo(_renderer.SamplesPerPixel));
        Assert.That(report.ToJson(), Does.Contain($"\"samplesPerPixel\":{_renderer.SamplesPerPixel}"));
        return BrightStage.Read(_target);
    }

    [Test]
    public void Depth_KeepsNearSamplesAndShowsTheFarSurfaceThroughTheRest()
    {
        _renderer.SetSamplesPerPixel(4);
        _renderer.BeginFrame(_target, Black, 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Side, Side));
        var paint = new MeshMaterial(White);
        _renderer.DrawMesh(_triangle, paint, Matrix4x4.CreateTranslation(0, 0, 0.25f), new Rgba(255, 0, 0, 255));
        _renderer.DrawMesh(_triangle, paint, Matrix4x4.CreateScale(4) * Matrix4x4.CreateTranslation(0, 0, 0.75f),
            new Rgba(0, 0, 255, 255));
        _renderer.EndFrame();
        var pixels = BrightStage.Read(_target);
        Assert.That(pixels[0], Is.EqualTo(255));
        Assert.That(pixels[^2], Is.EqualTo(255));
        Assert.That(Levels(pixels), Has.Length.GreaterThan(2));
        for (var i = 0; i < pixels.Length; i += 4)
        {
            Assert.That(pixels[i] + pixels[i + 2], Is.EqualTo(255).Within(1));
        }
    }

    [Test]
    public void SceneLinesAndPoints_HavePartialCoverageWhileInterfaceSpritesStaySharp()
    {
        _renderer.SetSamplesPerPixel(4);
        _renderer.BeginFrame(_target, Black, 1);
        var camera = OrthographicCamera.OverPixels(Side, Side);
        _renderer.UseCamera(RenderPass.Scene, camera);
        _renderer.UseCamera(RenderPass.Ui, camera);
        _renderer.DrawLine(RenderPass.Scene, [new(4, 4), new(60, 23)], 3, White);
        _renderer.DrawLine(RenderPass.Scene, [new(32, 36), new(32, 36)], 3, White);
        _renderer.DrawRectangle(RenderPass.Ui, new Vector2(10.25f, 50.25f), new Vector2(16, 8), White);
        _renderer.EndFrame();
        var pixels = BrightStage.Read(_target);
        var row = Side * OffscreenTarget.BytesPerPixel;
        Assert.That(Levels(pixels[..(row * 28)]), Has.Length.GreaterThan(2));
        Assert.That(Levels(pixels[(row * 28)..(row * 44)]), Has.Length.GreaterThan(2));
        Assert.That(Levels(pixels[(row * 44)..]), Is.EqualTo(new byte[] { 0, 255 }));
        Assert.That(Pixels.CountOtherThan(pixels, Side, new PixelBlock(10, 50, 16, 8), White), Is.Zero);
    }

    [Test]
    public void AlternatingScenes_ReuseTheirPicturesWithoutAllocating()
    {
        using var stage = new BrightStage(_app, _log);
        using var target = stage.Renderer.CreateOffscreenTarget(Side, Side);
        var bytes = Allocation.Measure(8, 64, frame =>
        {
            stage.Begin(target, Black);
            if (frame % 2 == 0)
            {
                stage.Renderer.UseBrightScene(BrightStage.Look);
            }

            stage.Glowing(new PixelBlock(10, 10, 32, 32), White, 4);
            stage.Renderer.EndFrame();
        });
        Assert.That(bytes, Is.Zero);
    }
}
