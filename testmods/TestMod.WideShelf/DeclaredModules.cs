// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod.WideShelf;

// The one module this mod brings: the shelf it widened, which is a type of the pack it depends on.
[assembly: DeclaredModules(typeof(WiderShelf))]
