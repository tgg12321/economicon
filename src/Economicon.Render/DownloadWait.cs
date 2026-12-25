// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// Wraps a capture's wait for its GPU copy, so a test can hold the download unfinished while frames go on and
/// release it later. Called on the capture thread; <paramref name="waitForTheCopy"/> must be called exactly
/// once, since it is what releases the capture's fence.
/// </summary>
internal delegate void DownloadWait(Action waitForTheCopy);
