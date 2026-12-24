// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One screen as a pack writes it. The widgets it is made of are defs of their own that name it
/// (<see cref="WidgetDef.Screen"/>), because a patch replaces a list whole and a screen holding its widgets in
/// a list could not be changed one widget at a time (work/m5-layout-files/progress.md, the T1 decision).
/// </summary>
/// <remarks>
/// It carries no field yet: a screen's ID and where it was written are what anything outside this run reads
/// of it, and both come from the def itself. A value that belongs to a whole screen rather than to one of its
/// widgets - the padding, gap or alignment of its root - becomes a field here when a task needs one.
/// </remarks>
public sealed record ScreenDef;
