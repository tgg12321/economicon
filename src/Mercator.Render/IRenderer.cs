// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;

namespace Mercator.Render;

/// <summary>
/// Draws the engine's frames on one GPU device: it makes the targets a frame draws into and the textures
/// sprites are drawn from, and runs one frame at a time between <see cref="BeginFrame(OffscreenTarget, Rgba, int)"/> and
/// <see cref="EndFrame"/>. A game or a mod draws through this and nothing else (design section 10).
/// </summary>
public interface IRenderer
{
    /// <summary>Samples per scene pixel supported and selected for this renderer.</summary>
    public int SamplesPerPixel { get; }

    /// <summary>Request 1, 2, 4 or 8 samples between frames. Unsupported counts round down.</summary>
    public void SetSamplesPerPixel(int samples);

    /// <summary>Scene time in seconds for this frame. Defaults to zero.</summary>
    public void UseTime(float seconds);

    /// <summary>
    /// Covers the view behind everything else drawn in it, using a material of a pack shader. Each view has one sky. A
    /// sky whose pictures are still loading is counted in <see cref="FrameReport.MeshInstancesSkipped"/>.
    /// </summary>
    public void DrawSky(MeshMaterial material);

    /// <summary>
    /// Starts the next view of the Scene pass: a part of the picture, in pixels, with a camera, a light and a sky of its
    /// own. What is given to Scene until the next call belongs to it and never shows outside it. A frame that never calls
    /// this has one view, the whole picture. A bright scene given no views of its own blooms in these.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The view is not inside the picture.</exception>
    /// <exception cref="ArgumentException">The view overlaps another of this frame.</exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, Scene was given a camera or a light before the first view, or the frame has
    /// <see cref="Renderer.MostViews"/> already.
    /// </exception>
    public void BeginView(in TexelRect view);

    /// <summary>
    /// The largest width or height a render target or a texture may have here: the device's where SDL names
    /// one, and otherwise the largest size all three of SDL's GPU backends guarantee
    /// (work/m4-render-core/progress.md, T2).
    /// </summary>
    public int MaxTargetSize { get; }

    /// <summary>
    /// Creates an empty indexed triangle mesh. Supply vertex and index limits for each replacement:
    /// 1 to int.MaxValue / 36 vertices and 3 to int.MaxValue / 4 indices, subject to available memory.
    /// Give a cell count above 0 for a mesh whose vertices carry cell numbers, which a lit material shades
    /// from a set of per-cell records (<see cref="CellRecords"/>); every number must be below it.
    /// Call <see cref="Mesh.UpdateAsync"/> to populate it.
    /// </summary>
    public Mesh CreateMesh(int maxVertices, int maxIndices, int maxCells = 0);

    /// <summary>
    /// A set of per-cell records a lit mesh is shaded from: a colour, a height along the normal and a glow for
    /// each cell (<see cref="CellRecord"/>). The records reach the GPU inside the frames' shared upload
    /// allowance, so a mesh drawn from the set before <see cref="CellRecords.IsReady"/> is skipped. The caller
    /// disposes it, before the <c>App</c> the renderer was created from.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The set holds no cells or more than int.MaxValue / 12, a cell's height is not finite, or a cell's glow
    /// is not a fraction from zero to one.
    /// </exception>
    /// <exception cref="PlatformException">SDL could not create the GPU buffer the records travel in.</exception>
    public CellRecords CreateCellRecords(ReadOnlySpan<CellRecord> records);

    /// <summary>
    /// Submit to Scene after giving its camera. Transform local points to world coordinates (row vectors,
    /// +Y down in world, Z from 0 near to 1 far). Sort with sprites by increasing key, ties in submission
    /// order. Opaque solid meshes write depth. Textured and translucent meshes and scene sprites
    /// (Z=.5) test only. Submit
    /// translucent layers back to front after opaque surfaces. Pending first uploads skip without waiting.
    /// Give a lit mesh that carries cell numbers the records they number: each vertex then stands out along
    /// its normal by its cell's height and takes its cell's colour and glow (<see cref="CellRecords"/>).
    /// Give a second set as <c>blendedWith</c> to draw the surface standing between the two, every cell
    /// between its own two records by <c>blend</c>, which is 0 at <c>cells</c> and 1 at <c>blendedWith</c>.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The mesh or either set of records belongs to another renderer, or records were given to a material
    /// that is not lit (<see cref="MeshMaterial.Lit"/>) or hold no more cells than the mesh's highest cell
    /// number; or one side of a blend was given without the other.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The blend is not a finite fraction from zero to one.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, the Scene pass was given no camera, a lit mesh was drawn before the pass was given
    /// its light, or a lit mesh carrying cell numbers was drawn from no records at all.
    /// </exception>
    public void DrawMesh(
        Mesh mesh, MeshMaterial material, in Matrix4x4 transform, Rgba tint, int sortKey = 0,
        CellRecords? cells = null, CellRecords? blendedWith = null, float blend = 0f);

    /// <summary>
    /// A target with no window, whose pixels can be read back to memory. The caller disposes it, before the
    /// <c>App</c> the renderer was created from.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A side is 0 or below, or over <see cref="MaxTargetSize"/>.
    /// </exception>
    public OffscreenTarget CreateOffscreenTarget(int width, int height);

    /// <summary>
    /// A target that draws on a window and shows what was drawn, in step with the display's refresh. The
    /// caller disposes it, before the window and the <c>App</c> the renderer was created from.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The window is larger than <see cref="MaxTargetSize"/> pixels on a side.
    /// </exception>
    /// <exception cref="PlatformException">SDL could not give the window a swapchain.</exception>
    public WindowTarget CreateWindowTarget(Window window);

    /// <summary>
    /// A texture from RGBA pixels, top row first, which sprites draw parts of. A colour that is not opaque is
    /// premultiplied, as every colour here is (<see cref="Rgba"/>). The caller disposes it, before the
    /// <c>App</c> the renderer was created from.
    /// </summary>
    /// <remarks>
    /// The pixels are copied to the GPU on a thread of the renderer's own and carried in over the frames
    /// that follow, so this never holds up a frame (design section 4.2): leave
    /// <paramref name="pixels"/> unchanged until <see cref="Texture.IsReady"/>, and expect a sprite of the
    /// texture to be skipped and counted in the frame's report until then.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A side is 0 or below, or over <see cref="MaxTargetSize"/>.
    /// </exception>
    /// <exception cref="ArgumentException">The pixels are not the texture's size.</exception>
    public Texture CreateTexture(int width, int height, ReadOnlyMemory<byte> pixels);

    /// <summary>
    /// Writes <paramref name="rows"/> rows of a texture that is already on the GPU, from
    /// <paramref name="firstRow"/> down, from RGBA pixels of those rows alone, top row first. This is how a
    /// picture a program fills in as it runs - a glyph atlas gaining glyphs - reaches the GPU without sending
    /// the whole of it again.
    /// </summary>
    /// <remarks>
    /// The pixels go the same way as a new texture's, on the renderer's own thread and over the frames that
    /// follow, bounded by the same per-frame limit: leave <paramref name="pixels"/> unchanged until
    /// <see cref="Texture.IsCarryingAWrite"/> is false. The texture goes on being drawn throughout, from the
    /// pixels it held before the write, so nothing it draws blinks out; what the write puts there appears a
    /// frame or two later. One write at a time, so a caller with more rows to send waits for the one in
    /// flight (<see cref="Texture.WritesFinished"/> counts those that have landed).
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The rows are not inside the texture.</exception>
    /// <exception cref="ArgumentException">The pixels are not those rows' size.</exception>
    /// <exception cref="InvalidOperationException">
    /// The texture's own pixels have not reached the GPU yet (<see cref="Texture.IsReady"/>), or a write of it
    /// is still being carried there (<see cref="Texture.IsCarryingAWrite"/>).
    /// </exception>
    public void WriteTexture(Texture texture, int firstRow, int rows, ReadOnlyMemory<byte> pixels);

    /// <summary>
    /// The texture a content pack holds under the <c>pack:name</c> ID <paramref name="id"/>, which the game's
    /// own content and a mod's reach the same way. The handle comes back at once and the file is read and
    /// decoded on a thread of the renderer's own, so this never holds up a frame; sprites may be drawn through
    /// the handle from the moment it exists. The renderer owns the handle and the texture behind it: the same
    /// ID asked for again gives the same handle, read once.
    /// </summary>
    /// <remarks>
    /// A sprite of a texture still loading, or of one whose file could not be read or decoded
    /// (<see cref="ArtTexture.Failure"/>), is skipped and counted in
    /// <see cref="FrameReport.SpritesSkipped"/>; <see cref="FrameReport.TexturesPending"/> and its two
    /// neighbours say how the loading is going.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The renderer was given no art source to read from.</exception>
    public ArtTexture LoadTexture(NamespacedId id);

    /// <summary>
    /// Starts a frame that draws into <paramref name="target"/>, clearing it to
    /// <paramref name="clearColour"/>. Each clear past the first is work for the GPU and next to none for the
    /// CPU, which is how a timing test makes a frame GPU-bound.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="clears"/> is 0 or below.</exception>
    /// <exception cref="InvalidOperationException">A frame is already running.</exception>
    public void BeginFrame(OffscreenTarget target, Rgba clearColour, int clears);

    /// <summary>
    /// Starts a frame that draws on <paramref name="target"/>'s window and is shown there when the frame
    /// ends, at the size the window's pixels are now: a window resized since the last frame is drawn at its
    /// new size, which <see cref="FrameReport.TargetWidth"/> and <see cref="FrameReport.TargetHeight"/> give.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="clears"/> is 0 or below.</exception>
    /// <exception cref="InvalidOperationException">A frame is already running.</exception>
    /// <exception cref="PlatformException">SDL could not make the window's new picture.</exception>
    public void BeginFrame(WindowTarget target, Rgba clearColour, int clears);

    /// <summary>
    /// Gives one of the frame's passes the camera it draws through. A pass takes one camera a frame, before
    /// the first sprite drawn into it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The pass draws nothing, or the camera's zoom is not above 0 and finite, or its position is not a pair
    /// of numbers.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, or this frame already gave that pass a camera.
    /// </exception>
    public void UseCamera(RenderPass pass, in OrthographicCamera camera);

    /// <summary>
    /// Gives one of the frame's passes a camera that draws the world in three dimensions, nearer things
    /// larger and in front of farther ones. A pass takes one camera a frame, before the first thing drawn
    /// into it; a sprite or a line drawn through one stands in the world's z = 0 plane.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The pass draws nothing, or the camera is one nothing can be drawn through: a number that is not
    /// finite, a field of view not above 0 and below half a turn, a near distance not above 0 or not nearer
    /// than the far one, a target the camera stands on, or an up that runs along its own line of sight.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, or this frame already gave that pass a camera.
    /// </exception>
    public void UseCamera(RenderPass pass, in PerspectiveCamera camera);

    /// <summary>
    /// Gives one of the frame's passes the sun and ambient light its lit meshes are shaded by
    /// (<see cref="MeshMaterial.Lit"/>). A pass takes one light a frame, before the first lit mesh drawn into
    /// it; a pass that draws no lit mesh needs none.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The pass draws nothing, or the direction towards the sun is not a world direction of three finite
    /// numbers and some length.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, or this frame already gave that pass a light.
    /// </exception>
    public void UseLight(RenderPass pass, in SceneLight light);

    /// <summary>
    /// Lets this frame's Scene pass hold light brighter than white, which then blooms and is brought to the
    /// screen by one tone curve. Overlays and the interface are drawn after it, untouched by either.
    /// The first bright frame makes what they are drawn with: ask for the scene on the loading screen's frames too.
    /// </summary>
    /// <param name="scene">How it is shown.</param>
    /// <param name="views">
    /// The parts of the picture, in pixels, whose bloom must not reach each other, such as the halves of a
    /// split window. None means the whole picture is one view. A pixel in no view gets no bloom.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">A value cannot be drawn with, or a view is not inside the picture.</exception>
    /// <exception cref="ArgumentException">Two views overlap.</exception>
    /// <exception cref="InvalidOperationException">No frame is running, or this frame already has a bright scene.</exception>
    public void UseBrightScene(in BrightScene scene, ReadOnlySpan<TexelRect> views = default);

    /// <summary>
    /// Cuts everything drawn into that pass after this call to the rectangle, in the pass's own world units.
    /// A pass holds the clip it was last given until the frame ends or it is given another; the clip belongs
    /// to the pass and to the frame, so no pass starts a frame clipped.
    /// </summary>
    /// <remarks>
    /// Sprites are axis-aligned, so the engine cuts each sprite's rectangle and texture coordinates rather
    /// than asking the GPU to scissor, and a clip therefore never splits a batch (progress.md, T7).
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The pass draws nothing.</exception>
    /// <exception cref="InvalidOperationException">No frame is running.</exception>
    public void ClipTo(RenderPass pass, in ClipRect clip);

    /// <summary>
    /// Fills a rectangle of the pass's world units with one colour, cut to the pass's clip, ordered among the
    /// pass's sprites by its sort key. The engine owns the texel it is drawn through, so a caller needs no
    /// texture of its own for a solid fill.
    /// </summary>
    /// <remarks>
    /// That texel reaches the GPU like any other texture, so rectangles drawn in a renderer's first frames
    /// are skipped and counted in <see cref="FrameReport.SpritesSkipped"/> until it has arrived.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The pass draws nothing.</exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, this frame gave that pass no camera, or the frame already holds as many sprites
    /// as <see cref="RendererSettings.SpritesPerFrame"/> allows.
    /// </exception>
    public void DrawRectangle(RenderPass pass, Vector2 position, Vector2 size, Rgba tint, int sortKey = 0);

    /// <summary>
    /// Draws one line of <paramref name="width"/> world units through <paramref name="points"/>, joining each
    /// point to the next, cut to the pass's clip and ordered among the pass's sprites and meshes by
    /// <paramref name="sortKey"/>. A line needs no texture, so a caller draws one with nothing to load.
    /// </summary>
    /// <remarks>
    /// Each segment reaches half a width past both of its ends, so two segments that meet both cover the
    /// circle of the line's width around the point they meet at and no gap opens at the join, whatever the
    /// angle. Two points in the same place are drawn as that circle alone.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="points"/> holds fewer than two points.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The pass draws nothing, the width is not above 0 and finite, or a point is not a pair of finite numbers.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, this frame gave that pass no camera, or the frame already holds as many segments
    /// as <see cref="RendererSettings.LineSegmentsPerFrame"/> allows; a line that does not fit is left out whole.
    /// </exception>
    public void DrawLine(RenderPass pass, ReadOnlySpan<Vector2> points, float width, Rgba tint, int sortKey = 0);

    /// <summary>
    /// Takes one sprite for one of the frame's passes, drawn through the camera that pass was given. The frame
    /// draws its passes in <see cref="RenderPass"/>'s order, and within a pass draws the sprites from the
    /// lowest <see cref="Sprite.SortKey"/> to the highest, equal keys in the order they were given, however
    /// it batches them.
    /// </summary>
    /// <remarks>
    /// A sprite whose texture has not finished reaching the GPU (<see cref="Texture.IsReady"/>) is not
    /// drawn and is counted in <see cref="FrameReport.SpritesSkipped"/>: a frame never waits for an upload.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The pass takes no sprite, the material's filter is not one of the engine's, or the sprite's part of
    /// its texture is not inside it.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, this frame gave that pass no camera, or the frame already holds as many sprites
    /// as <see cref="RendererSettings.SpritesPerFrame"/> allows.
    /// </exception>
    public void DrawSprite(RenderPass pass, Texture texture, Material material, in Sprite sprite);

    /// <summary>
    /// Takes a run of sprites that share a pass, a texture and a material, in the order the span holds them,
    /// drawn exactly as the same sprites given one at a time to the overload above.
    /// </summary>
    /// <remarks>
    /// The pass, the texture and the material are judged once for the whole run rather than once a sprite,
    /// which is what a view hands its sprites over in runs for; each sprite's own part of the texture is
    /// still judged. A run whose texture has not finished reaching the GPU draws nothing and counts every
    /// sprite it held in <see cref="FrameReport.SpritesSkipped"/>. A sprite the texture does not hold throws,
    /// and the sprites of the run before it are drawn, as they would have been one at a time.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The pass takes no sprite, the material's filter is not one of the engine's, or one sprite's part of
    /// its texture is not inside it.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// No frame is running, this frame gave that pass no camera, or the frame already holds as many sprites
    /// as <see cref="RendererSettings.SpritesPerFrame"/> allows.
    /// </exception>
    public void DrawSprites(RenderPass pass, Texture texture, Material material, ReadOnlySpan<Sprite> sprites);

    /// <summary>
    /// Takes one sprite drawn from a texture asked for by its ID (<see cref="LoadTexture"/>), the same as the
    /// overload above once that texture has loaded.
    /// </summary>
    /// <remarks>
    /// While it is still loading, and if it failed to load, the sprite is skipped and counted in
    /// <see cref="FrameReport.SpritesSkipped"/>: there is nothing yet to check its part of the texture
    /// against, so a sprite the loaded texture will not hold is only found once it has loaded.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The pass takes no sprite.</exception>
    /// <exception cref="InvalidOperationException">No frame is running, or this frame gave that pass no camera.</exception>
    public void DrawSprite(RenderPass pass, ArtTexture art, Material material, in Sprite sprite);

    /// <summary>
    /// Submits the frame without waiting for it. The report carries this submission's counts and
    /// CPU time alongside the latest observed completion. The report is reused by the renderer.
    /// </summary>
    /// <exception cref="InvalidOperationException">No frame is running.</exception>
    public FrameReport EndFrame();
}
