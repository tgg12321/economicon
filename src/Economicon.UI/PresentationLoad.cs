// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// Builds the look and the wording a switch is to put in use. A <see cref="PresentationSwitch"/> runs this
/// off the frame thread, because resolving a theme, reading its art out of the packs and checking a language
/// is heavy one-off work (design section 4.2). <see cref="PresentationContent.Switching"/> is the one every
/// host uses.
/// </summary>
/// <param name="faults">
/// Where anything wrong with the content is reported, with its pack, file and line. A load that reported a
/// fault, or answered nothing, leaves the look and the wording already in use in use.
/// </param>
public delegate PresentationSet? PresentationLoad(ICollection<ContentError> faults);
