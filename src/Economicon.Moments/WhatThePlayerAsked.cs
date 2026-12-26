// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Moments;

/// <summary>What a click or a press on one of the note box's two controls asked the report for.</summary>
internal enum WhatThePlayerAsked
{
    /// <summary>Neither control was used since this was last read.</summary>
    Nothing,

    /// <summary>Finish the report with the note standing in the field.</summary>
    ToSubmit,

    /// <summary>Give the moment up: publish nothing and let go of what was gathered for it.</summary>
    ToCancel,
}
