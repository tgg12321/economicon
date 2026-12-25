// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace IdleGame.Presentation;

/// <summary>
/// What the last frame of <see cref="WorkshopsView"/> drew: the picture every workshop was drawn with and
/// the material its yard was, each named by the ID a pack gives it, how many of each reached the GPU and in
/// how many draw calls. An agent reads it instead of opening a window (design principle 7).
/// </summary>
/// <param name="Picture">The art ID every workshop's sprite was drawn from.</param>
/// <param name="Yard">The material ID every patch of yard was drawn with.</param>
/// <param name="ShownTick">The tick whose workshops the frame drew, or null while none has arrived.</param>
/// <param name="Workshops">How many workshops the game published for that frame to draw.</param>
/// <param name="Sprites">How many sprites the frame drew, which is one per workshop once the art has arrived.</param>
/// <param name="SpriteDrawCalls">How many times the frame told the GPU to draw sprites.</param>
/// <param name="Patches">How many patches of yard the frame drew, one under each workshop.</param>
/// <param name="PatchDrawCalls">How many times the frame told the GPU to draw them.</param>
/// <param name="Ready">
/// Whether the frames have every resource the workshops are drawn with. Until they have, a frame draws what
/// has arrived rather than waiting, so fewer sprites reach the GPU than there are workshops.
/// </param>
public sealed record WorkshopsDrawn(
    NamespacedId Picture,
    NamespacedId Yard,
    long? ShownTick,
    int Workshops,
    int Sprites,
    int SpriteDrawCalls,
    int Patches,
    int PatchDrawCalls,
    bool Ready)
{
    /// <summary>Writes the drawing as one JSON object, under the property name the caller gives.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    public void Write(Utf8JsonWriter json, string property)
    {
        ArgumentNullException.ThrowIfNull(json);
        json.WriteStartObject(property);
        json.WriteString("picture", this.Picture.ToString());
        json.WriteString("yard", this.Yard.ToString());
        if (this.ShownTick is { } tick)
        {
            json.WriteNumber("shownTick", tick);
        }
        else
        {
            json.WriteNull("shownTick");
        }

        json.WriteNumber("workshops", this.Workshops);
        json.WriteNumber("sprites", this.Sprites);
        json.WriteNumber("spriteDrawCalls", this.SpriteDrawCalls);
        json.WriteNumber("patches", this.Patches);
        json.WriteNumber("patchDrawCalls", this.PatchDrawCalls);
        json.WriteBoolean("ready", this.Ready);
        json.WriteEndObject();
    }
}
