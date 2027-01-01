# The shader compiler on this PC

Only changing a `.hlsl` file needs it: the compiled forms are committed, and every build without the tool uses them.

**Where it stands.** In the worktree `mercator--shader-tool`, beside the main checkout:
`tmp/shader-tool/tool/shadercross.exe`, with the five DLLs it needs. The folder is git-ignored, so removing that
worktree deletes the tool. Keep the worktree, or copy the `tool` folder out first.

**Using it from another worktree.** Run this in PowerShell at that worktree's root, then commit what changed under
`Shaders/Compiled/`:

```powershell
dotnet build src/Mercator.Render "-p:Shadercross=$(Resolve-Path ../mercator--shader-tool/tmp/shader-tool/tool/shadercross.exe)"
```

The path must be absolute, which `Resolve-Path` sees to. Only shaders newer than their compiled forms are compiled.
The shaders of `tests/Mercator.Render.Tests` compile the same way, by building that project instead.

**Rebuilding it.** While the worktree stands, run its `tmp/shader-tool/build.cmd` (about half a minute, nothing
installed). From nothing, entry T9 of [the GPU spike's progress](../work/m4-gpu-spike/progress.md) has the four
pinned downloads, their fingerprints and the commands. Besides what T9 says:

- It needs Visual Studio 2022 with the C++ desktop workload, which brings MSVC, CMake and Ninja.
- Create `shadercross-src/external/DirectXShaderCompiler-binaries/windows` before unpacking DXC into it.
- Check the result: touch every `.hlsl` file, build as above, and `git status` must stay clean.
