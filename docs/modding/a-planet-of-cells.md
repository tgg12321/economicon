# A planet of cells, drawn from per-cell records

A world map on a sphere - a hex planet, a province map, a globe of tiles - is one mesh whose shape never
changes and a small record per cell that changes every frame. The engine carries the shape to the graphics
card once; after that a frame replaces the records alone, and the lit shader reads each vertex's cell number
to find its colour, how far the cell stands out along its normal, and its glow.

Everything here is the public render API. A game reaches it the same way a mod with code does
(`docs/modding/code-mods.md`), and the engine's own bench scene (`presentation:planet-load`, 400,002 cells) is
built out of exactly these calls.

## The mesh is a cap per cell

Give each cell a fan of triangles of its own - its own corners, its own cell number on every vertex, and the
cell's own direction as the normal on every vertex. A cell then rises and shades as one flat cap, which is
what makes the surface read as cells rather than as a smooth ball:

```csharp
var mesh = renderer.CreateMesh(vertices, indices, maxCells: cells);
await mesh.UpdateAsync(positions, normals, texels, triangles, cellNumbers);

var records = renderer.CreateCellRecords(firstRecords);
renderer.DrawMesh(mesh, MeshMaterial.Lit(white, opacity: 1), transform, white, cells: records);
```

A later frame replaces the records without sending the shape again, and blends between two sets if the world
is recorded in steps:

```csharp
if (!records.IsReplacing)
{
    records.Replace(nextRecords);
}

renderer.DrawMesh(mesh, material, transform, white, cells: records, blendedWith: later, blend: 0.5f);
```

## Prepare the records off the thread that draws

`Replace` checks and packs every record on the thread that calls it. At four hundred thousand cells that is
work a frame feels: on the engine's own bench planet of 400,002 cells, the frames that packed a full set ran
a 99th percentile of 1.92 to 2.57 ms and a worst frame of 2.24 to 3.22 ms.

`ReplaceOffTheFrame` hands the set over instead of packing it. The call counts the records and queues the
work; the checking and the packing run on a thread of the pool, so the frame does nothing that grows with the
number of cells. The same planet over the same runs, prepared off the frame: a 99th percentile of 1.40 ms and
a worst frame of 1.43 to 1.55 ms, against a budget of 6.9 and 13.9 ms, and nothing allocated a frame. The
median does not move, because a median frame of either shape is waiting on the pace of the frames in flight
rather than working. What the hand-over buys is the tail: the 99th percentile falls by a quarter to a half,
and the worst frame stops wandering with whatever else the machine is doing
(`work/cell-records-off-frame/progress.md`, T6).

It promises everything `Replace` does. The records travel in the frames' shared upload allowance beside
textures and meshes, over as many frames as that takes; the set goes on drawing the records it already holds
until every new one has arrived, so no frame draws half a planet; and handing one over allocates nothing. It
differs in two ways, and both are the price of the work running somewhere else.

**The memory handed over is the engine's until the preparing clears.** `ReplaceOffTheFrame` takes a
`ReadOnlyMemory<CellRecord>` and another thread reads it, so writing into that array before `IsPreparing`
clears draws cells of two different worlds at once. When it clears, the array is the caller's own again: the
engine holds its own packed copy from then on, and the next set may be written into it while this one is
still being carried to the GPU. `IsReplacing` stays true for that journey, and is what a frame asks before
handing another set over.

**A record no lit mesh can be drawn from is refused, not thrown.** The check runs where there is no call left
to throw out of, so the reason lands on `Refusal`, naming the cell, and the set goes on drawing the records it
already holds. A game that hands records over this way reads `Refusal` after a replacement rather than
catching an exception.

The engine's stand-in presentation mod hands a surface's records over exactly this way, through the public
render API alone. The file is in `testmods/TestMod.Presentation/`, and the engine's own tests compile it and
draw with it:

```csharp title="WidgetTower.OffTheFrame.cs"
// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Render;

namespace TestMod.Presentation;

/// <summary>
/// The tower's walls handed over with the checking and the packing done off the thread that draws, which is
/// how a game changes a surface of hundreds of thousands of cells without the frame doing work per cell.
/// </summary>
public sealed partial class WidgetTower
{
    /// <summary>
    /// Hands the walls a new record each, checked and packed off the thread that draws. The hand-over itself
    /// counts the records and queues the work; nothing in it grows with the number of cells.
    /// <para>
    /// The engine reads <paramref name="walls"/> on another thread, so leave it alone until
    /// <see cref="IsPreparingTheRecolouring"/> clears. That is the moment it is the caller's own again: the
    /// engine draws its own copy from then on, and the next set may be written into it while this one is
    /// still being carried to the GPU.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A record for each wall was not given.</exception>
    /// <exception cref="InvalidOperationException">The last hand-over has not arrived yet.</exception>
    public void RecolourOffTheFrame(ReadOnlyMemory<CellRecord> walls) => _records.ReplaceOffTheFrame(walls);

    /// <summary>
    /// Whether the engine is still reading the walls handed to <see cref="RecolourOffTheFrame"/>.
    /// <see cref="IsRecolouring"/> stays true for the journey to the GPU after this has cleared.
    /// </summary>
    public bool IsPreparingTheRecolouring => _records.IsPreparing;

    /// <summary>
    /// Why the last hand-over was refused, naming the wall at fault, or null if none was. A wall no lit mesh
    /// can be drawn from is found off the thread that draws, where there is no call left to throw out of, so
    /// the reason waits here and the tower goes on drawing the records it already holds.
    /// </summary>
    public string? RecolouringRefused => _records.Refusal;

    /// <summary>
    /// The thread that checked and packed the last hand-over, which beside <see cref="FrameReport.FrameThread"/>
    /// says where the work per cell really ran, without a window to look at.
    /// </summary>
    public int RecolouringPackedOnThread => _records.ThreadThatPacked;
}
```

Keep two arrays of records, not one. The frame swaps them over as it hands one to the engine, so the thread
writing the next set always has an array nobody is reading - the frame hands a set over only once the last
one has arrived, and the engine is reading the one it was handed. One more array of records is the whole cost
of never waiting; at 400,002 cells that is 4.8 MB. The bench scene
`presentation:planet-load-off-the-frame` is built this way, with a thread of its own writing records while
the planet turns.

Where the work ran is readable without a window. The frame's report says how many of the drawn sets' records
that frame checked and packed itself - zero for a hand-over - and which thread packed the last replacement,
beside the thread that ran the frame.

## Stitch the caps together, or the surface has holes in it

Each cap stands at its own cell's height, so two neighbours at different heights leave a slit between them,
and a corner where three cells meet leaves a three-sided gap. Through those the night side of the planet, or
the sky behind it, shows as dark dots sprinkled over the surface - single pixels and short runs, worst where
the relief is sharpest. The caps have to be joined to each other.

No new vertices are needed. A corner where three cells meet is **already** three vertices, one of each cell,
at the same place; each carries its own cell's number, so each follows its own cell's height. Three kinds of
triangle close the surface:

- **The caps**, a fan per cell as above.
- **A wall along every side two cells share**: two triangles over the four corners the two caps already hold
  there. Walk it from the lower-numbered cell of the pair, so each side is walled once.
- **A triangle at every corner three cells meet**, joining the three vertices they hold there. The three
  walls that meet at such a corner leave exactly this triangle open between them.

Wind the stitching against the caps it joins: a cap walks its own boundary one way round, so the wall walks
that side back the other way. The whole surface is then wound one way throughout, which is the test worth
writing - **every side of every triangle is walked once each way**. A surface that passes it is closed, and a
closed surface stays closed however far each cell is raised, at rest and halfway through a blend alike.

## What it costs

Three times the triangles of the caps alone, and not one extra vertex or byte of upload: the stitching is
indices into vertices the caps already carry. On the engine's 400,002-cell bench scene at 2560x1440 that is
4,799,996 triangles against 1,599,996, and the frame's median went from 0.38 ms to 1.06 ms against a budget of
3 ms, with nothing allocated per frame (`work/lit-planets/progress.md`, T9).

A wall takes its shading from the two cells it joins, so a cliff between high land and low sea reads as a
step with a darker face - which is what relief on a cell map should look like.

A record itself costs 12 bytes of a frame's upload allowance (`CellRecords.BytesPerCell`), so a full set for
400,002 cells is 4,800,024 bytes and arrives over about 220 frames at the default allowance, shared with
whatever textures and meshes are travelling beside it. That is the pace a replacement can follow a
replacement at, whichever way it is handed over.
