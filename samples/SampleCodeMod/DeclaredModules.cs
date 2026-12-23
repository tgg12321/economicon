// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using SampleCodeMod;

// The modules this assembly brings, written once. The loader makes exactly these and looks at no other type
// here, so a class the line leaves out is never touched (docs/formats/pack-code.md).
[assembly: DeclaredModules(typeof(TallyModule))]
