// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

/// <summary>Draw during this callback only. The host owns frame submission and the borrowed input.</summary>
public delegate void DrawView(ViewFrame frame);
