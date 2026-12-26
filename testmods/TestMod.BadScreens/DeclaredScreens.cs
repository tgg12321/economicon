// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Mods;
using TestMod.BadScreens;

// A declaration naming a type that cannot be the screens of a pack, which the loader says before it makes
// anything at all.
[assembly: DeclaredScreens(typeof(NotTheScreens))]
