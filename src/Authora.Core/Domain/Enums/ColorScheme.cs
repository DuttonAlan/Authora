// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     Defines whether the sign-in and account pages are light or dark.
/// </summary>
public enum ColorScheme
{
    /// <summary>
    ///     Follows the appearance of the User's system.
    /// </summary>
    System = 0,

    /// <summary>
    ///     Always light.
    /// </summary>
    Light = 1,

    /// <summary>
    ///     Always dark.
    /// </summary>
    Dark = 2
}
