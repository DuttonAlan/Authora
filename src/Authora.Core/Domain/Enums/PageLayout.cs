// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     Defines how the sign-in, consent and sign-out pages are laid out.
/// </summary>
public enum PageLayout
{
    /// <summary>
    ///     One column in the middle of the page.
    /// </summary>
    Centered = 0,

    /// <summary>
    ///     The column on a card, over the background image if one is set.
    /// </summary>
    Card = 1,

    /// <summary>
    ///     The background image, or the accent color, on one half and the column on the other. On narrow screens the
    ///     column only.
    /// </summary>
    Split = 2
}
