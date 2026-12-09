// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     Defines the pattern behind the content of the admin interface and of the sign-in, consent and account pages.
/// </summary>
public enum BackgroundPattern
{
    /// <summary>
    ///     A plain background.
    /// </summary>
    None = 0,

    /// <summary>
    ///     A faint grid of squares, like drafting paper. Behind a background image of the Card layout, the image covers it.
    /// </summary>
    Grid = 1
}
