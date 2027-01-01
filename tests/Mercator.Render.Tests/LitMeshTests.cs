// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class LitMeshTests
{
    // A square target, so the camera's field of view spans the same world angle both ways.
    private const int Side = 64;

    private const float QuarterTurn = float.Pi / 2f;

    // A camera 4 world units back from the surfaces, which at a quarter-turn field of view sees 8 units of
    // the z = 0 plane across and down; a quad of 10 units therefore covers every pixel.
    private const float Back = 4f;
    private const float Near = 0.2f;
    private const float Far = 100f;
    private const float Across = 10f;

    private App _app;
    private JsonLinesLog _log;

    [OneTimeSetUp]
    public void CreateTheAppAndTheLog()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        }
        catch
        {
            DisposeTheLogAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        try
        {
            _log?.Dispose();
        }
        finally
        {
            _app?.Dispose();
        }
    }

    private static Rgba White => new(255, 255, 255, 255);

    private static Rgba Ambient => new(64, 64, 64, 255);

    // The sun shines straight along the world's +z axis, which is the way the camera looks: a surface whose
    // normal points back at the camera faces it squarely.
    private static SceneLight SunBehindTheCamera => new(new Vector3(0, 0, -1), White, Ambient);

    [TestCase(0f, 0f, 0f, TestName = "ADirectionOfNoLength")]
    [TestCase(float.NaN, 0f, -1f, TestName = "ADirectionThatIsNotANumber")]
    [TestCase(0f, float.PositiveInfinity, -1f, TestName = "ADirectionWithoutEnd")]
    public void SceneLight_WithSuchADirectionToTheSun_SaysWhichPartIsAtFault(float x, float y, float z)
    {
        var light = new SceneLight(new Vector3(x, y, z), White, Ambient);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(() => light.ThrowIfItCannotLightAScene("light"));

        Assert.That(fault!.Message, Does.Contain("towards the sun"));
    }

    [Test]
    public void SceneLight_WithADirectionOfAnyLength_IsAcceptedAndPointsTheSameWay()
    {
        var light = new SceneLight(new Vector3(0, 0, -7), White, Ambient);

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => light.ThrowIfItCannotLightAScene("light"));
            Assert.That(light.UnitToTheSun, Is.EqualTo(new Vector3(0, 0, -1)));
        });
    }

    // A mod reaches the lit shader by name, so the catalogue lists it with the inputs a material def may give
    // it: a colour and an opacity, and no texture (questions.md, A1).
    [Test]
    public void ShaderListing_HoldsTheLitMeshShaderWithItsTypedParameters()
    {
        var shaders = new EngineShaders();

        Assert.Multiple(() =>
        {
            Assert.That(shaders.LitMesh, Is.EqualTo(new NamespacedId("engine:mesh-lit")));
            Assert.That(
                shaders.Resolve(shaders.LitMesh)!.Parameters,
                Is.EquivalentTo(new Dictionary<string, ShaderParameter>(StringComparer.Ordinal)
                {
                    ["colour"] = ShaderParameter.Colour,
                    ["opacity"] = ShaderParameter.Number,
                }));
            Assert.That(shaders.ForMesh(MeshMaterial.Lit(White, opacity: 1)).Id, Is.EqualTo(shaders.LitMesh));
            Assert.That(shaders.ToJson(), Does.Contain("engine:mesh-lit"));
        });
    }

    [Test]
    public void LitMaterial_IsLitAndCarriesNoTexture()
    {
        var material = MeshMaterial.Lit(White, opacity: 0.5f);

        Assert.Multiple(() =>
        {
            Assert.That(material.IsLit, Is.True);
            Assert.That(material.Texture, Is.Null);
            Assert.That(material.Opacity, Is.EqualTo(0.5f));
            Assert.That(new MeshMaterial(White, texture: null, opacity: 1).IsLit, Is.False);
        });
    }

    // A lit material the pass has no light for would be shaded by whatever the shader's constants held, so
    // the frame says which pass is missing what rather than drawing it (.claude/rules/visibility.md).
    [Test]
    public void DrawMesh_WithALitMaterialAndNoLightGivenToThePass_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, new Vector3(0, 0, -1));

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);

        var fault = Assert.Throws<InvalidOperationException>(
            () => renderer.DrawMesh(quad, MeshMaterial.Lit(White, opacity: 1), Covering, White));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("Scene").And.Contain("no light"));
    }

    [Test]
    public void UseLight_TwiceInOneFrame_RefusesTheSecond()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);

        var fault = Assert.Throws<InvalidOperationException>(
            () => renderer.UseLight(RenderPass.Scene, SunBehindTheCamera));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("one light a frame"));
    }

    [Test]
    public void UseLight_WithADirectionOfNoLength_NamesThePartAtFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);

        renderer.BeginFrame(target, ClearColour, clears: 1);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(
            () => renderer.UseLight(RenderPass.Scene, new SceneLight(Vector3.Zero, White, Ambient)));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("towards the sun"));
    }

    [Test]
    public void UseLight_OnThePassThatDrawsNothing_RefusesIt()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);

        renderer.BeginFrame(target, ClearColour, clears: 1);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => renderer.UseLight(RenderPass.Shadows, SunBehindTheCamera));
        renderer.EndFrame();
    }

    [Test]
    public void UseLight_InAFrameOfItsOwn_IsForgottenWhenTheNextFrameBegins()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, new Vector3(0, 0, -1));

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, MeshMaterial.Lit(White, opacity: 1), Covering, White);
        renderer.EndFrame();

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);

        var fault = Assert.Throws<InvalidOperationException>(
            () => renderer.DrawMesh(quad, MeshMaterial.Lit(White, opacity: 1), Covering, White));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("no light"));
    }

    // The sun lights a surface by how squarely it faces it, and the ambient light reaches every surface
    // whichever way it faces: a white surface facing the sun takes its colour in full, one facing away takes
    // the quarter the ambient gives, and one at sixty degrees takes the ambient and half the sun.
    [TestCase(0f, 0f, -1f, 255, TestName = "FacingTheSun")]
    [TestCase(0f, 0f, 1f, 64, TestName = "FacingAway")]
    [TestCase(0.8660254f, 0f, -0.5f, 192, TestName = "AtASlantOfSixtyDegrees")]
    public void DrawMesh_WithALitMaterial_ShadesTheSurfaceByHowSquarelyItFacesTheSun(
        float x, float y, float z, int expected)
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");
        var pixels = DrawTheQuad(new Vector3(x, y, z), MeshMaterial.Lit(White, opacity: 1), $"facing-{x}-{z}");

        // The GPU computes the shading, so a channel may land either side of a half (progress.md, T4).
        Assert.That(
            Pixels.FurthestChannelFrom(
                pixels, Side, new PixelBlock(0, 0, Side, Side), new Rgba((byte)expected, (byte)expected, (byte)expected, 255)),
            Is.LessThanOrEqualTo(1));
    }

    // An instance's own transform turns the mesh's normals with it, so the same quad is lit differently
    // depending on how it is turned. The sun stands at forty-five degrees in the world's x-y plane and the
    // quad's normals point along +x in the mesh: a quarter turn takes them to +y, which still faces the sun,
    // and a half turn takes them to -x, which does not. A rotation sent the other way round, or left out,
    // gives the dark result for the quarter turn and the bright one for the half.
    [TestCase(0f, 244, TestName = "NotTurned")]
    [TestCase(float.Pi / 2f, 244, TestName = "TurnedAQuarterTowardsTheSun")]
    [TestCase(float.Pi, 64, TestName = "TurnedHalfAwayFromTheSun")]
    public void DrawMesh_WithALitMaterialOnATurnedInstance_ShadesByTheNormalTheTurnTakesItTo(
        float turn, int expected)
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, Vector3.UnitX);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, new SceneLight(new Vector3(1, 1, 0), White, Ambient));
        renderer.DrawMesh(quad, MeshMaterial.Lit(White, opacity: 1), Matrix4x4.CreateRotationZ(turn) * Covering, White);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);

        Assert.That(
            Pixels.FurthestChannelFrom(
                pixels, Side, new PixelBlock(0, 0, Side, Side), new Rgba((byte)expected, (byte)expected, (byte)expected, 255)),
            Is.LessThanOrEqualTo(1));
    }

    // The shading reads a normal of its own at every pixel, not one for the whole surface: a quad whose left
    // corners face the sun and whose right corners point square to it is a gradient across the picture,
    // which is what keeps a curved surface from showing the bands a per-corner shading leaves
    // (progress.md, T4).
    [Test]
    public void DrawMesh_WithALitMaterialAndCornersFacingDifferentWays_ShadesEveryPixelByItsOwnNormal()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = renderer.CreateMesh(4, 6);
        Vector3[] corners = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector3[] normals = [new(0, 0, -1), new(1, 0, 0), new(1, 0, 0), new(0, 0, -1)];
        quad.UpdateAsync(corners, normals, new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 })
            .GetAwaiter().GetResult();
        WaitUntilItIsOnTheGpu(renderer, target, quad);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, MeshMaterial.Lit(White, opacity: 1), Covering, White);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);
        using var writes = new PictureWrites();
        writes.Save(target, Path.Combine(AppContext.BaseDirectory, "lit-mesh-across-a-gradient.png"));
        writes.WaitForEveryPicture();

        var greys = RedAcrossTheMiddleRow(pixels);

        Assert.Multiple(() =>
        {
            Assert.That(greys[0], Is.EqualTo(255), "the left edge, whose corners face the sun");
            Assert.That(greys[^1], Is.LessThan(128), "the right edge, which has turned away from the sun");
            Assert.That(greys, Is.Ordered.Descending, "the shading from the lit edge to the dark one");
            Assert.That(greys.Distinct().Count(), Is.GreaterThan(Side / 2), "shades across the middle row");
        });
    }

    // The red channel of the picture's middle row, left to right, which on a white surface is its shading.
    private static byte[] RedAcrossTheMiddleRow(byte[] pixels)
    {
        var row = Side / 2 * Side * OffscreenTarget.BytesPerPixel;
        var reds = new byte[Side];
        for (var column = 0; column < Side; column++)
        {
            reds[column] = pixels[row + (column * OffscreenTarget.BytesPerPixel)];
        }

        return reds;
    }

    // What the scene was lit by has to be readable without a window (.claude/rules/visibility.md): the
    // frame's own report carries it, and says plainly when a frame drew with no light at all.
    [Test]
    public void FrameReport_OfASceneGivenALight_CarriesTheSunAndTheAmbient()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        var report = renderer.EndFrame();

        Assert.Multiple(() =>
        {
            Assert.That(report.SceneLight, Is.EqualTo(SunBehindTheCamera));
            Assert.That(
                report.ToJson(),
                Does.Contain(
                    "\"sceneLight\":{\"toTheSun\":[0,0,-1],\"sunColour\":[255,255,255,255],\"ambientColour\":[64,64,64,255]}"));
        });
    }

    [Test]
    public void FrameReport_OfASceneGivenNoLight_SaysThereWasNone()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        var report = renderer.EndFrame();

        Assert.Multiple(() =>
        {
            Assert.That(report.SceneLight, Is.Null);
            Assert.That(report.ToJson(), Does.Contain("\"sceneLight\":null"));
        });
    }

    // The lit shader is two more pipelines beside the three that drew before it, and widening the instance
    // record and describing the vertex attributes per variant could have moved what the unlit ones read.
    // Both unlit materials still draw exactly what they drew, in a frame that was given a light as well.
    [Test]
    public void DrawMesh_WithTheUnlitMaterials_DrawsExactlyThePixelsItDrewBefore()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, new Vector3(0, 0, -1));
        using var red = renderer.CreateTexture(1, 1, new byte[] { 255, 0, 0, 255 });
        Uploads.Finish(renderer, target, red);
        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        var paint = new Rgba(128, 64, 32, 255);

        Draw(new MeshMaterial(paint, texture: null, opacity: 1));
        target.ReadPixels(pixels);
        Assert.That(Pixels.CountOtherThan(pixels, paint.Red, paint.Green, paint.Blue, paint.Alpha), Is.Zero, "the unlit solid material");

        Draw(new MeshMaterial(White, red, opacity: 1));
        target.ReadPixels(pixels);
        Assert.That(Pixels.CountOtherThan(pixels, 255, 0, 0, 255), Is.Zero, "the unlit textured material");

        void Draw(MeshMaterial material)
        {
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.UseCamera(RenderPass.Scene, Camera);
            renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
            renderer.DrawMesh(quad, material, Covering, White);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }
    }

    // Giving a pass its light and drawing a lit mesh are frame work, and a frame that allocates is a hitch
    // waiting to happen (.claude/rules/performance.md).
    [Test]
    public void DrawMesh_WithALitMaterialFrameAfterFrame_AllocatesNothing()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, new Vector3(0, 0, -1));
        DrawALitFrame(renderer, target, quad);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 16; frame++)
        {
            DrawALitFrame(renderer, target, quad);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    private static void DrawALitFrame(Renderer renderer, OffscreenTarget target, Mesh quad)
    {
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, MeshMaterial.Lit(White, opacity: 1), Covering, White);
        renderer.EndFrame();
    }

    // A lit material a data mod gives an opacity to is translucent like any other: it blends over what is
    // behind it, and it writes no depth, so a surface drawn behind it afterwards still reaches the picture
    // (IRenderer.DrawMesh). A lit translucent mesh sent down the depth-writing pipeline would hide it.
    [Test]
    public void DrawMesh_WithATranslucentLitMaterial_BlendsAndLeavesTheDepthAlone()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, new Vector3(0, 0, -1));
        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        var half = 128f / 255f;

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, MeshMaterial.Lit(White, half), Covering, White);
        renderer.EndFrame();
        target.ReadPixels(pixels);

        // Half of the lit white surface over half of the colour the frame was cleared to.
        Assert.That(
            Pixels.FurthestChannelFrom(pixels, Side, new PixelBlock(0, 0, Side, Side), new Rgba(144, 160, 192, 255)),
            Is.LessThanOrEqualTo(1),
            "the translucent lit surface over the cleared picture");

        var behind = new Rgba(0, 255, 0, 255);
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, MeshMaterial.Lit(White, half), Covering, White);
        renderer.DrawMesh(
            quad, new MeshMaterial(behind), Covering * Matrix4x4.CreateTranslation(0, 0, 0.5f), White, sortKey: 1);
        renderer.EndFrame();
        target.ReadPixels(pixels);

        Assert.That(
            Pixels.CountOtherThan(pixels, behind.Red, behind.Green, behind.Blue, behind.Alpha),
            Is.Zero,
            "the opaque surface drawn behind the translucent lit one");
    }

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static PerspectiveCamera Camera =>
        new(new Vector3(0, 0, -Back), Vector3.Zero, Vector3.UnitY, QuarterTurn, Near, Far);

    // Big enough that the quad covers every pixel of the target, so no pixel reads the clear colour.
    private static Matrix4x4 Covering => Matrix4x4.CreateScale(Across / 2f);

    // One frame drawing a quad that covers the picture, facing the given way, and the pixels it left.
    private byte[] DrawTheQuad(Vector3 normal, MeshMaterial material, string picture)
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, normal);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, material, Covering, White);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);

        // The picture itself, so an agent can look at the shading (.claude/rules/visibility.md).
        using var writes = new PictureWrites();
        writes.Save(target, Path.Combine(AppContext.BaseDirectory, $"lit-mesh-{picture}.png"));
        writes.WaitForEveryPicture();
        return pixels;
    }

    private Renderer NewRenderer() => new(
        _app,
        new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame: 1, 16384),
        _log);

    // A square in the world's z = 0 plane whose every corner carries the same normal, so the whole surface
    // faces one way.
    private static Mesh Quad(Renderer renderer, OffscreenTarget target, Vector3 normal)
    {
        var quad = renderer.CreateMesh(4, 6);
        Vector3[] corners = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector3[] normals = [normal, normal, normal, normal];
        quad.UpdateAsync(corners, normals, new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 })
            .GetAwaiter().GetResult();
        WaitUntilItIsOnTheGpu(renderer, target, quad);
        return quad;
    }

    private static void WaitUntilItIsOnTheGpu(Renderer renderer, OffscreenTarget target, Mesh quad)
    {
        for (var frame = 0; frame < 64 && !quad.IsReady; frame++)
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10)), Is.True);
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }

        Assert.That(quad.IsReady, Is.True, "the quad never reached the GPU");
    }
}
