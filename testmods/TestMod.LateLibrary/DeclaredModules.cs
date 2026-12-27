// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Sim;
using TestMod.LateLibrary;

// The one module this mod brings, which asks its pack's library for what it depends on.
[assembly: DeclaredModules(typeof(ShelfAskingItsLibraryLate))]
