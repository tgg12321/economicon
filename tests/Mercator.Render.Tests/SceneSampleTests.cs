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
    private Renderer _reading;
    private Renderer _capping;
    private OffscreenTarget _target;
    private Mesh _triangle;

    [OneTimeSetUp]
    public void Start()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _renderer = new Renderer(_app, new RendererSettings(2, 8, 65536) { SamplesPerPixel = 1 }, _log);
        _reading = new Renderer(_app, new RendererSettings(2, 8, 65536), _log, art: null, offered: null, mayReadSamples: true);
        _capping = new Renderer(_app, new RendererSettings(2, 8, 65536), _log, art: null, offered: null, mayReadSamples: false);
        _target = _renderer.CreateOffscreenTarget(Side, Side);
        _triangle = Upload([new(0, 0, 0), new(Side, 0, 0), new(0, Side / 2, 0)], [0, 1, 2]);
    }

    [OneTimeTearDown]
    public void Stop()
    {
        _triangle?.Dispose();
        _target?.Dispose();
        _reading?.Dispose();
        _capping?.Dispose();
        _renderer?.Dispose();
        _log?.Dispose();
        _app?.Dispose();
    }

    private Mesh Upload(Vector3[] points, uint[] indices, Renderer? onto = null)
    {
        var renderer = onto ?? _renderer;
        var mesh = renderer.CreateMesh(points.Length, indices.Length);
        mesh.UpdateAsync(points, new Vector3[points.Length], new Vector2[points.Length], indices).GetAwaiter().GetResult();
        for (var frame = 0; frame < 64 && !mesh.IsReady; frame++)
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10)), Is.True);
            renderer.BeginFrame(_target, Black, 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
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

    [TestCase(true)]
    [TestCase(false)]
    public void Disc_AtAThousandTimesWhite_HasEvenQuarterSteps(bool reading)
    {
        var renderer = reading ? _reading : _capping;
        using var disc = Disc(renderer);
        var pixels = DrawDiscs(renderer, disc, White, MeshMaterial.MostGlow, Black, bloom: 0, scale: 1);
        BrightStage.Save(_target, $"bright-disc-{(reading ? "read" : "capped")}.png");
        var levels = Levels(pixels);
        Assert.That(levels, Has.Length.EqualTo(5));
        for (var i = 0; i < levels.Length; i++)
        {
            Assert.That(levels[i], Is.EqualTo(255 * i / 4f).Within(1));
        }
    }

    private static readonly Rgba Night = new(6, 10, 22, 255);
    private static readonly Rgba Dusk = new(50, 60, 90, 255);

    // The last number is how far apart of 255 the two may be: the colour behind a coloured light is only estimated.
    private static IEnumerable<TestCaseData> BrightThings =>
    [
        new TestCaseData(White, 1000f, Night, 0f, 1f, 1).SetArgDisplayNames("white"),
        new TestCaseData(White, 1000f, Night, 0.5f, 0.02f, 1).SetArgDisplayNames("a star smaller than a pixel"),
        new TestCaseData(new Rgba(255, 120, 40, 255), 8f, Night, 0f, 1f, 1).SetArgDisplayNames("orange"),
        new TestCaseData(new Rgba(255, 120, 40, 255), 8f, Night, 0.5f, 1f, 1).SetArgDisplayNames("orange in bloom"),
        new TestCaseData(new Rgba(40, 90, 255, 255), 3f, Night, 0.5f, 0.3f, 4).SetArgDisplayNames("small and blue in bloom"),
        new TestCaseData(new Rgba(200, 180, 160, 255), 1f, Night, 0.5f, 1f, 1).SetArgDisplayNames("no brighter than white"),
        new TestCaseData(new Rgba(255, 120, 40, 255), 8f, Dusk, 0.5f, 1f, 10).SetArgDisplayNames("orange at dusk"),
    ];

    [TestCaseSource(nameof(BrightThings))]
    public void Outlines_WithCappedSamples_LookAsTheyDoWhenEverySampleIsRead(
        Rgba colour, float glow, Rgba behind, float bloom, float scale, int mostApart)
    {
        var pictures = new List<byte[]>();
        foreach (var renderer in new[] { _reading, _capping })
        {
            using var disc = Disc(renderer);
            pictures.Add(DrawDiscs(renderer, disc, colour, glow, behind, bloom, scale));
            BrightStage.Save(_target, $"outline-{colour.Green}-{behind.Red}-{bloom}-{scale}-{(pictures.Count == 1 ? "read" : "capped")}.png");
        }

        var most = pictures[0].Zip(pictures[1], static (one, other) => Math.Abs(one - other)).Max();
        TestContext.Out.WriteLine($"most {most} of 255 apart");
        Assert.That(pictures[0].Distinct().Count(), Is.GreaterThan(4));
        Assert.That(most, Is.LessThanOrEqualTo(mostApart));
    }

    [Test]
    public void Samples_AreReadOnlyWhereThatIsCheapForTheCard() =>
        Assert.That(BrightShowing.ReadsSamplesCheaply(_app), Is.EqualTo(_app.GpuBackend is not "vulkan"));

    private Mesh Disc(Renderer renderer)
    {
        const int sides = 128;
        var points = new Vector3[sides + 1];
        var indices = new uint[sides * 3];
        for (var i = 0; i < sides; i++)
        {
            var (y, x) = MathF.SinCos(i * MathF.Tau / sides);
            points[i + 1] = new Vector3(x, y, 0) * 25;
            indices[i * 3 + 1] = (uint)i + 1;
            indices[i * 3 + 2] = (uint)((i + 1) % sides) + 1;
        }

        return Upload(points, indices, renderer);
    }

    private byte[] DrawDiscs(Renderer renderer, Mesh disc, Rgba colour, float glow, Rgba behind, float bloom, float scale)
    {
        renderer.BeginFrame(_target, behind, 1);
        renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Side, Side));
        renderer.UseBrightScene(BrightStage.Look with { BloomStrength = bloom });
        var where = Matrix4x4.CreateScale(scale, scale, 1) * Matrix4x4.CreateTranslation(32, 32, 0.25f);
        renderer.DrawMesh(disc, new MeshMaterial(colour) { Glow = glow }, where, White);
        renderer.EndFrame();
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
