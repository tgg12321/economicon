// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text.Json;
using Mercator.Content;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    private const int ViewSide = 48;

    private static readonly SceneLight Dawn = new(new Vector3(1, 0, -1), new Rgba(200, 120, 60, 255), new Rgba(20, 30, 60, 255));
    private static readonly SceneLight Noon = new(-Vector3.UnitZ, new Rgba(90, 200, 250, 255), default);

    private PackSetAndStage OpenViews()
    {
        CopyProbe("PackProbe.vert");
        CopyProbe("PackProbe.frag");
        return new PackSetAndStage(Open(Shader(ProbeDefaults, "PackProbe")), ViewSide * 2, ViewSide);
    }

    private sealed class PackSetAndStage(PackSet packs, int width, int height) : IDisposable
    {
        internal PackStage Stage { get; } = new(packs, width, height);

        internal MeshMaterial Load() => Ready(Stage, packs).Material;

        public void Dispose()
        {
            Stage.Dispose();
            packs.Dispose();
        }
    }

    private static void Show(MeshMaterial material, int what, float strength = 1)
    {
        material.Parameters!.SetNumber("shown", what);
        material.Parameters.SetNumber("strength", strength);
    }

    private static void DrawLeft(PackStage stage, MeshMaterial probe)
    {
        stage.Renderer.UseCamera(
            RenderPass.Scene, new PerspectiveCamera(new Vector3(0, 0, -3), Vector3.Zero, Vector3.UnitY, 1, 0.1f, 100));
        stage.Renderer.UseLight(RenderPass.Scene, Dawn);
        Show(probe, what: 2);
        stage.Renderer.DrawSky(probe);
        stage.Draw(MeshMaterial.Lit(Opaque, 1), depth: 1, size: 0.8f, key: 5);
        Show(probe, what: 5);
        stage.Draw(probe, depth: 0, size: 0.4f);
    }

    private static void DrawRight(PackStage stage, MeshMaterial probe)
    {
        stage.Renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 10));
        stage.Renderer.UseLight(RenderPass.Scene, Noon);
        Show(probe, what: 0, strength: 4);
        stage.Renderer.DrawSky(probe with { Glow = 0.1f });
        Show(probe, what: 5);
        stage.Draw(probe, size: 7, key: -5);
        stage.Renderer.DrawRectangle(RenderPass.Scene, new Vector2(-2, -2), new Vector2(1, 3), Red, sortKey: -4);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Views_EachWithItsCameraLightAndSky_LookAsTheyDoAlone(bool isBright)
    {
        using var opened = OpenViews();
        var stage = opened.Stage;
        var probe = opened.Load();
        using var alone = stage.Renderer.CreateOffscreenTarget(ViewSide, ViewSide);
        stage.Renderer.BeginFrame(stage.Target, BrightStage.Dark, 1);
        BrightenIfAsked();
        stage.Renderer.BeginView(new TexelRect(0, 0, ViewSide, ViewSide));
        DrawLeft(stage, probe);
        stage.Renderer.BeginView(new TexelRect(ViewSide, 0, ViewSide, ViewSide));
        DrawRight(stage, probe);
        var report = stage.Renderer.EndFrame();
        Assert.That(report.BrightViews, Is.EqualTo(isBright ? 2 : 0));
        using var json = JsonDocument.Parse(report.ToJson());
        var both = stage.Read();
        BrightStage.Save(stage.Target, $"pack-two-views-{isBright}.png");

        Assert.That(Furthest(DrawLeft, ViewSide * 0), Is.LessThanOrEqualTo(isBright ? 1 : 0), "the left view");
        Assert.That(Furthest(DrawRight, ViewSide), Is.LessThanOrEqualTo(isBright ? 1 : 0), "the right view");
        var views = json.RootElement.GetProperty("sceneViews");
        Assert.That(views.GetArrayLength(), Is.EqualTo(2));
        Assert.That(views[1].GetProperty("left").GetInt32(), Is.EqualTo(ViewSide));
        Assert.That(views[1].GetProperty("sky").GetString(), Is.EqualTo("base:ink"));
        Assert.That(views[0].GetProperty("eye").GetRawText(), Is.EqualTo("[0,0,-3]"));
        Assert.That(views[0].GetProperty("light").GetProperty("sunColour")[0].GetInt32(), Is.EqualTo(200));

        void BrightenIfAsked()
        {
            if (isBright)
            {
                stage.Renderer.UseBrightScene(BrightStage.Look);
            }
        }

        int Furthest(Action<PackStage, MeshMaterial> draw, int left)
        {
            stage.Renderer.BeginFrame(alone, BrightStage.Dark, 1);
            BrightenIfAsked();
            draw(stage, probe);
            stage.Renderer.EndFrame();
            var one = stage.Read(alone);
            return Enumerable.Range(0, one.Length).Max(at =>
                Math.Abs(one[at] - both[(((at / 4 / ViewSide * stage.Target.Width) + left + (at / 4 % ViewSide)) * 4) + (at % 4)]));
        }
    }

    [Test]
    public void Views_DrawnFrameAfterFrame_AllocateNothing()
    {
        using var opened = OpenViews();
        var stage = opened.Stage;
        var probe = opened.Load();
        Draw();
        Draw();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 16; frame++)
        {
            Draw();
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);

        void Draw()
        {
            stage.Renderer.BeginFrame(stage.Target, default, 1);
            stage.Renderer.UseBrightScene(BrightStage.Look);
            stage.Renderer.BeginView(new TexelRect(0, 0, ViewSide, ViewSide));
            DrawLeft(stage, probe);
            stage.Renderer.BeginView(new TexelRect(ViewSide, 0, ViewSide, ViewSide));
            DrawRight(stage, probe);
            stage.Renderer.EndFrame();
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Views_ThatClipAndAreDrawnOver_LeaveTheNextViewAndTheOverlaysWhole(bool isBright)
    {
        using var opened = OpenViews();
        var stage = opened.Stage;
        stage.Renderer.BeginFrame(stage.Target, default, 1);
        if (isBright)
        {
            stage.Renderer.UseBrightScene(BrightStage.Look);
        }

        for (var view = 0; view < 2; view++)
        {
            stage.Renderer.BeginView(new TexelRect(view * ViewSide, 0, ViewSide, ViewSide));
            stage.Renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(ViewSide, ViewSide));
            if (view == 0)
            {
                stage.Renderer.ClipTo(RenderPass.Scene, new ClipRect(new Vector2(0, 0), new Vector2(ViewSide, 8)));
            }

            stage.Renderer.DrawRectangle(RenderPass.Scene, Vector2.Zero, new Vector2(ViewSide * 2, ViewSide), Red);
        }

        stage.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(ViewSide * 2, ViewSide));
        stage.Renderer.DrawRectangle(RenderPass.Overlays, new Vector2(0, 40), new Vector2(ViewSide * 2, 8), Green);
        stage.Renderer.EndFrame();

        Assert.That(stage.Pixel(20, 4).Red, Is.GreaterThan(200), "inside the first view's clip");
        Assert.That(stage.Pixel(20, 20), Is.EqualTo(default(Rgba)), "outside it");
        Assert.That(stage.Pixel(ViewSide + 20, 20).Red, Is.GreaterThan(200), "the second view");
        Assert.That(stage.Pixel(4, 44), Is.EqualTo(Green), "the overlay on the left");
        Assert.That(stage.Pixel((ViewSide * 2) - 4, 44), Is.EqualTo(Green), "the overlay on the right");
    }

    [Test]
    public void BeginView_ThatCannotStandBesideTheOthers_IsRefused()
    {
        using var opened = OpenViews();
        var stage = opened.Stage;
        stage.Begin();
        Assert.Throws<InvalidOperationException>(() => Begin(0, 8), "after the camera");
        stage.Renderer.EndFrame();
        stage.Renderer.BeginFrame(stage.Target, default, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => Begin(90, 8), "outside the picture");
        for (var view = 0; view < Renderer.MostViews; view++)
        {
            Begin(view, 1);
        }

        Assert.Throws<InvalidOperationException>(() => Begin(40, 1), "one too many");
        stage.Renderer.EndFrame();
        stage.Renderer.BeginFrame(stage.Target, default, 1);
        Begin(0, 8);
        Assert.Throws<ArgumentException>(() => Begin(7, 8), "over its neighbour");
        stage.Renderer.EndFrame();

        void Begin(int left, int width) => stage.Renderer.BeginView(new TexelRect(left, 0, width, 8));
    }

    [Test]
    public void UseTime_GivenInTheLastView_IsTheWholeFrames()
    {
        using var opened = OpenViews();
        var stage = opened.Stage;
        var probe = opened.Load();
        Show(probe, what: 3);
        stage.Renderer.BeginFrame(stage.Target, default, 1);
        for (var view = 0; view < 2; view++)
        {
            stage.Renderer.BeginView(new TexelRect(view * ViewSide, 0, ViewSide, ViewSide));
            stage.Renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 1));
            stage.Renderer.DrawSky(probe);
        }

        stage.Renderer.UseTime(0.2f);
        stage.Renderer.EndFrame();
        Assert.That(Pixels.CountOtherThan(stage.Read(), 51, 51, 51, 255), Is.Zero);
    }
}
