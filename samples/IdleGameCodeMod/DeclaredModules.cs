// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using IdleGameCodeMod;

// The modules this mod brings, in one line: the loader makes exactly these and reads no other type of the
// assembly, so nothing of a mod runs that the mod did not declare.
[assembly: DeclaredModules(typeof(SalvageModule))]
