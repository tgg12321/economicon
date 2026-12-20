// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Reports clean stage boundaries to the memory profile. Reporting stops at the first refused stage.
/// </summary>
internal delegate void ContentStageWatch(ContentStage finished);
