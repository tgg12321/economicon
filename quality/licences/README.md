# The licence of everything a release build ships

One folder per dependency, named exactly as the package that brings it, holding that dependency's licence
text verbatim. The packing step (`quality/Economicon.Pack.targets`) copies the folder of every package a
build ships into `licences/` inside the build, and refuses to pack a project that brings a package with no
folder here.

A package whose id ends in the system it was built for (`Microsoft.NETCore.App.Runtime.win-x64`) is recorded
under the name without it, because the same licence covers every system's build of it.

Eight of the nine dependencies below declare their licence as an SPDX expression in their package and carry
no licence text at all, so the text has to be on record here; see the decision record in
`work/m7-release-build/progress.md` (T4). Where the text was taken from:

| Folder | Licence | Taken from |
|--------|---------|------------|
| `FontStashSharp.Base` | Zlib | `FontStashSharp/FontStashSharp.Base`, `LICENSE.txt` at commit `55d5212` (the commit its package names) |
| `FontStashSharp.Rasterizers.StbTrueTypeNext` | Zlib | the same repository and commit: one package per assembly, one licence |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | MIT | `LICENSE.TXT` of the .NET runtime pack: the same .NET Foundation MIT licence, and the package carries no text |
| `Microsoft.Extensions.Logging.Abstractions` | MIT | the same |
| `Microsoft.NETCore.App.Runtime` | MIT | `LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT` of `microsoft.netcore.app.runtime.win-x64` 10.0.16, the runtime pack the build ships |
| `NVorbis` | MIT | the `LICENSE` file inside the `NVorbis` 0.10.5 package, which is the one package here that declares a licence file |
| `StbTrueTypeNext` | Unlicense OR MIT | `nothings/stb`, `LICENSE`: the C port's own dual licence, which its README says the port is under |
| `System.IO.Hashing` | MIT | `LICENSE.TXT` of the .NET runtime pack, as the two packages above |
| `ppy.SDL3-CS` | MIT and Zlib | two files: the bindings' MIT (`ppy/SDL3-CS`, `LICENCE` at commit `442a5a2`) and SDL's own Zlib (`libsdl-org/SDL`, `LICENSE.txt`), because the package ships both the C# bindings and the SDL native library, and the package declares only the first |

`SDL3.dll` reports version 3.5.0 and "Copyright (C) 2026 Sam Lantinga"; SDL has no 3.5.0 release tag, so
`SDL3-LICENSE.txt` is SDL's licence file as it stands on `main`, whose copyright line covers 2026.

The build's own licence - the engine's and the game's - is the repository's `LICENSE`, which the packing step
copies to `licences/LICENSE.txt`. It is not recorded here: a repository has one, and copying it would mean
keeping two in step.

The text is each licence's wording verbatim; the line endings are the repository's, because git normalises
them on the way in. No licence here asks for its bytes rather than its words.
