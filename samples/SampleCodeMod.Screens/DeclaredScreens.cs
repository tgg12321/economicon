// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Mods;
using SampleCodeMod.Screens;

// The screens this assembly brings, written once, as the mod's simulation half declares its modules: the
// loader makes exactly these and looks at no other type here (docs/formats/pack-code.md).
[assembly: DeclaredScreens(typeof(TallyScreens))]
