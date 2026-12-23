// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod;

// The modules this mod brings, as a mod declares them: one line, listing the types, so the loader makes these
// and reads no other type of the assembly (design section 4.6). InspectionModule and StockroomModule are left
// out because each takes a constructor argument, which a declared module may not: tests make those two
// themselves. UndeclaredModule is left out to prove that a type the list omits is never made.
[assembly: DeclaredModules(
    typeof(WidgetModule),
    typeof(CatalogueModule),
    typeof(FloorModule),
    typeof(OrdersModule),
    typeof(TillModule),
    typeof(WorkshopModule),
    typeof(DispatchModule),
    typeof(NightShiftModule))]
