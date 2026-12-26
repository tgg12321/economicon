// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Mods;
using TestMod.ScreensThrow;

// The one screens type this mod brings, which cannot be made at all.
[assembly: DeclaredScreens(typeof(ScreensThatWillNotOpen))]
