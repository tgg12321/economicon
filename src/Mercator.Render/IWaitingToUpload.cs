// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

/// <summary>
/// What an <see cref="UploadHandoff{T}"/> links its items by. The item carries the link itself, so handing one
/// over allocates nothing.
/// </summary>
internal interface IWaitingToUpload<T>
    where T : class, IWaitingToUpload<T>
{
    public T? NextWaitingToUpload { get; set; }
}
