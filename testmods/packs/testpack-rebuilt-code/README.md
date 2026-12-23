# The committed pack that carries code

This is the only pack in the repo whose `code/` folder holds an assembly, and the only assembly committed
here at all. It is a pack as a player would have installed it: the mod's file, not a build of this repo.

## Why the bytes are committed and not built

The code part of a content fingerprint is a hash over exactly the bytes an assembly was loaded from, and CI
compares that fingerprint between Windows, Linux and macOS. A build's own bytes carry the machine it was
built on - a mod built in this checkout holds the absolute path of its own debug file - so a pack whose code
each machine rebuilt could never give one number, and the comparison would be red for a reason that says
nothing about the engine. The committed file is the same file everywhere, so the only thing left for the
comparison to find is a hash that is not of the bytes alone
(work/m6-code-fingerprint/progress.md, T7, has the decision and its measurements).

## What it carries

`code/TestMod.Rebuilt.dll` is the first build of `testmods/TestMod.Rebuilt.One`, the stand-in mod that is
built twice under one assembly name, one module ID and one version. Its other build,
`testmods/TestMod.Rebuilt.Two`, is what the save, replay and session refusals are proved against: nothing a
manifest or a module says tells the two apart, only these bytes.

## Rebuilding it

Only when the assembly stops loading - the engine API it was built against moved under it. The hash changes,
so `CommittedCodePackTests` has to be given the new number; nothing else is recorded anywhere.

```
dotnet build testmods/TestMod.Rebuilt.One -c Release -p:DebugType=none -o tmp/rebuilt-one
cp tmp/rebuilt-one/TestMod.Rebuilt.dll testmods/packs/testpack-rebuilt-code/code/TestMod.Rebuilt.dll
dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll content code testmods/packs/testpack-rebuilt-code
```

`-p:DebugType=none` is what keeps the machine out of the file: with the default debug files, the assembly
carries the absolute path of the `.pdb` beside it, which would commit one machine's folder layout.
