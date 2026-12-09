// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     Defines the design of the admin interface and of the sign-in, consent and account pages.
/// </summary>
public enum PageDesign
{
    /// <summary>
    ///     Soft cards with faint shadows, in the greys and corners of the Branding.
    /// </summary>
    Default = 0,

    /// <summary>
    ///     A technical, editorial look: warm paper, square boxes drawn with hairlines and corner marks, a faint drafting
    ///     grid, and numbered mono labels. It uses its own greys and square corners; the accent stays the Branding's.
    /// </summary>
    Box = 1
}
