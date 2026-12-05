// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     Defines how round the corners of fields, buttons and messages on the sign-in and account pages are.
/// </summary>
public enum CornerStyle
{
    /// <summary>
    ///     Nearly square corners.
    /// </summary>
    Sharp = 0,

    /// <summary>
    ///     Slightly rounded corners.
    /// </summary>
    Rounded = 1,

    /// <summary>
    ///     Strongly rounded corners.
    /// </summary>
    Round = 2
}
