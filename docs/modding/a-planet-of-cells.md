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
