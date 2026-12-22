// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod.Authority;

// The authority-tier mod's own modules, declared exactly as the lockstep mod's are: the tier a loader reports
// comes from the assembly's own stamp, never from this list (design section 5).
[assembly: DeclaredModules(typeof(ClimateModule), typeof(ThawModule))]
