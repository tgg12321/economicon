// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod.BadDeclaration;

// A declaration with both mistakes a modder can make in one: a type that is no module at all, and a module
// that cannot be made without arguments. The compiler takes either, so the loader is what has to say what is
// wrong with them, and it says both at once rather than one load per mistake.
[assembly: DeclaredModules(typeof(string), typeof(SizedFloorModule))]
