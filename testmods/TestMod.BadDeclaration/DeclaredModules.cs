// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod.BadDeclaration;

// A declaration with every mistake a modder can make in one: a type that is no module at all, a hole where a
// type should be, and a module that cannot be made without arguments. The compiler takes all three, so the
// loader is what has to say what is wrong with them, and it says all of them at once rather than one load
// per mistake.
[assembly: DeclaredModules(typeof(string), null!, typeof(SizedFloorModule))]
