// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod.NeedsLibrary;

// The one module this mod brings, which reads its own name out of the library its pack carries.
[assembly: DeclaredModules(typeof(ShelfFromALibrary))]
