// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using Mercator.Content;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    private const int BallRows = 96;
    private const int BallColumns = 2 * BallRows;

    private static readonly SceneLight Evening = new(
        new Vector3(-0.8f, 0.5f, -0.5f), new Rgba(255, 226, 196, 255), new Rgba(22, 26, 40, 255));

    private sealed class ExampleStage : IDisposable
    {
        private readonly PackSet _packs = PackSet.Open([Path.Combine(AppContext.BaseDirectory, "sky-and-rock")]);

        internal ExampleStage(int width, int height, int sprites = 4)
        {
            Stage = new PackStage(_packs, width, height, sprites: sprites);
            var (materials, sky) = Ready(Stage, _packs, new NamespacedId("testpack.sky-and-rock:night"));
            Sky = sky;
            Ember = Now("testpack.sky-and-rock:ember");
            Cold = Now("testpack.sky-and-rock:cold");
            Ball = Stage.Renderer.CreateMesh((BallRows + 1) * (BallColumns + 1), BallRows * BallColumns * 6);
            var (points, triangles) = Globe();
            Ball.UpdateAsync(points, points, new Vector2[points.Length], triangles).GetAwaiter().GetResult();
            Stage.RunUntil(() => Ball.IsReady);

            MeshMaterial Now(string id)
            {
                Assert.That(materials.TryResolve(new NamespacedId(id), out var material), Is.True);
                return material;
            }
        }

        internal PackStage Stage { get; }

        internal MeshMaterial Sky { get; }

        internal MeshMaterial Ember { get; }

        internal MeshMaterial Cold { get; }

        private Mesh Ball { get; }

        internal void Begin(bool isBright = false)
        {
            Stage.Renderer.BeginFrame(Stage.Target, default, 1);
            Stage.Renderer.UseTime(4);
            if (isBright)
            {
                Stage.Renderer.UseBrightScene(BrightStage.Look);
            }

            Stage.Renderer.UseCamera(RenderPass.Scene, new PerspectiveCamera(
                new Vector3(0, 0, -6), new Vector3(0, 0.6f, 0), Vector3.UnitY, 1, 0.1f, 100));
            Stage.Renderer.UseLight(RenderPass.Scene, Evening);
        }

        internal void Rock(MeshMaterial material, Vector3 place, float size, float turn = 0) =>
            Stage.Renderer.DrawMesh(
                Ball,
                material,
                Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(place),
                Opaque);

        private static (Vector3[] Points, uint[] Triangles) Globe()
        {
            var points = new List<Vector3>();
            var triangles = new List<uint>();
            for (var row = 0; row <= BallRows; row++)
            {
                var (height, spread) = float.SinCos((float.Pi * row / BallRows) - (float.Pi / 2));
                for (var column = 0; column <= BallColumns; column++)
                {
                    var (z, x) = float.SinCos(float.Tau * (column % BallColumns) / BallColumns);
                    points.Add(new Vector3(x * spread, height, z * spread));
                    if (row < BallRows && column < BallColumns)
                    {
                        var at = (uint)((row * (BallColumns + 1)) + column);
                        var above = at + BallColumns + 1;
                        triangles.AddRange([at, above, above + 1, at, above + 1, at + 1]);
                    }
                }
            }

            return ([.. points], [.. triangles]);
        }

        public void Dispose()
        {
            Ball.Dispose();
            Stage.Dispose();
            _packs.Dispose();
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ExamplePack_SkyAndRocks_AreDrawn(bool isBright)
    {
        using var example = new ExampleStage(1280, 720);
        example.Begin(isBright);
        example.Stage.Renderer.DrawSky(example.Sky);
        example.Rock(example.Ember, new Vector3(-1.6f, 0, 0), 1.3f);
        example.Rock(example.Cold, new Vector3(2.4f, 1.2f, 2), 1, turn: 2);
        example.Rock(example.Ember, new Vector3(1.1f, -1.1f, -1), 0.5f, turn: 1);
        var report = example.Stage.Renderer.EndFrame();
        BrightStage.Save(example.Stage.Target, $"example-{(isBright ? "bright" : "ordinary")}.png");
        var pixels = example.Stage.Read();
        var hot = Enumerable.Range(0, pixels.Length / 4)
            .Count(at => pixels[at * 4] > 220 && pixels[(at * 4) + 2] < 160);
        Assert.That(report.MeshInstancesSkipped, Is.Zero);
        Assert.That(hot, Is.InRange(500, 60_000), "pixels of a glowing crack");
    }

    [Test]
    public void ExampleSky_Grid_ShowsOnlyBesideTheClouds()
    {
        const int width = 640;
        const int height = 360;
        using var example = new ExampleStage(width, height);
        var with = Draw(grid: 0.4f, clear: 0);
        BrightStage.Save(example.Stage.Target, "example-sky.png");
        Assert.That(
            Differing(with, Draw(grid: 0, clear: 0)), Is.InRange(width * height / 200, width * height / 3), "some clouds");
        Assert.That(Differing(Draw(grid: 0.4f, clear: 2), Draw(grid: 0, clear: 2)), Is.Zero, "no cloud");

        byte[] Draw(float grid, float clear)
        {
            example.Sky.Parameters!.SetNumber("grid-light", grid);
            example.Sky.Parameters.SetNumber("clear", clear);
            example.Begin();
            example.Stage.Renderer.DrawSky(example.Sky);
            example.Stage.Renderer.EndFrame();
            return example.Stage.Read();
        }

        static int Differing(byte[] one, byte[] other) => Enumerable.Range(0, one.Length / 4)
            .Count(at => !one.AsSpan(at * 4, 4).SequenceEqual(other.AsSpan(at * 4, 4)));
    }

    [Test]
    public void ExampleRock_Height_MovesItsOutline()
    {
        using var example = new ExampleStage(320, 180);
        var round = Covered(height: 0);
        var lumpy = Covered(height: 0.55f);
        Assert.That(
            round.Zip(lumpy).Count(pair => pair.First != pair.Second), Is.GreaterThan(round.Count(on => on) / 40));

        bool[] Covered(float height)
        {
            example.Ember.Parameters!.SetNumber("height", height);
            example.Begin();
            example.Rock(example.Ember, Vector3.Zero, 2);
            example.Stage.Renderer.EndFrame();
            var pixels = example.Stage.Read();
            return [.. Enumerable.Range(0, pixels.Length / 4).Select(at => pixels[(at * 4) + 3] != 0)];
        }
    }

    [TestCase(1600, 900)]
    [TestCase(2560, 1440)]
    [Category("Slow")]
    [NonParallelizable]
    public void ExamplePack_ReportsWhatItCostsTheGraphicsCard(int width, int height)
    {
        const int mostLayers = 1024;
        using var example = new ExampleStage(width, height, mostLayers);
        example.Stage.Renderer.SetSamplesPerPixel(1);
        (string Name, int SkyDetail, int RockDetail, bool IsBright)[] ways =
        [
            ("nothing", 0, 0, false),
            ("sky", 5, 0, false),
            ("sky, detail 2", 2, 0, false),
            ("rock", 0, 4, false),
            ("rock, detail 2", 0, 2, false),
            ("bright scene alone", 0, 0, true),
            ("sky and rock, bright", 5, 4, true),
            ("sky and rock, detail 2, bright", 2, 2, true),
        ];

        // The interval between two finished frames is the card's own time only while the card is what they wait for.
        var layers = 1;
        while (layers < mostLayers && Median(Time(example, 0, 0, isBright: false, layers)) < 2)
        {
            layers *= 2;
        }

        var times = ways.Select(_ => new List<double>()).ToArray();
        for (var round = 0; round < 5; round++)
        {
            for (var way = 0; way < ways.Length; way++)
            {
                var (_, sky, rock, isBright) = ways[way];
                times[way].AddRange(Time(example, sky, rock, isBright, layers));
            }
        }

        var medians = times.Select(Median).ToArray();
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{example.Stage.Backend} {example.Stage.Device} {width}x{height}, {layers} layers, {medians[0]:F2} ms"));
        for (var way = 1; way < ways.Length; way++)
        {
            TestContext.Out.WriteLine(string.Create(
                CultureInfo.InvariantCulture, $"{ways[way].Name}: added {medians[way] - medians[0]:F2} ms"));
        }

        Assert.That(medians, Has.All.Positive);
    }

    private static List<double> Time(ExampleStage example, int skyDetail, int rockDetail, bool isBright, int layers)
    {
        const int settling = 10;
        var milliseconds = new List<double>();
        var size = new Vector2(example.Stage.Target.Width, example.Stage.Target.Height);
        example.Sky.Parameters!.SetNumber("detail", skyDetail);
        example.Ember.Parameters!.SetNumber("detail", rockDetail);
        for (var frame = 0; frame < 36; frame++)
        {
            example.Begin(isBright);
            if (skyDetail > 0)
            {
                example.Stage.Renderer.DrawSky(example.Sky);
            }

            if (rockDetail > 0)
            {
                example.Rock(example.Ember, new Vector3(0, 0.6f, 0), 2.4f);
            }

            example.Stage.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels((int)size.X, (int)size.Y));
            for (var layer = 0; layer < layers; layer++)
            {
                example.Stage.Renderer.DrawRectangle(RenderPass.Overlays, Vector2.Zero, size, new Rgba(1, 1, 1, 2));
            }

            var report = example.Stage.Renderer.EndFrame();
            if (frame >= settling)
            {
                milliseconds.Add(report.FrameTime.TotalMilliseconds);
            }
        }

        return milliseconds;
    }

    private static double Median(List<double> times)
    {
        times.Sort();
        return times[times.Count / 2];
    }
}
