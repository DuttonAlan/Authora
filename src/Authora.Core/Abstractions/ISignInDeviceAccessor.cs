// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Abstractions;

/// <summary>
///     Reads and writes the token that identifies the browser of the current request, see
///     <see cref="Domain.Entities.KnownDevice"/>.
/// </summary>
public interface ISignInDeviceAccessor
{
    /// <summary>
    ///     The token the browser sent, or null. Chosen by the sender, so it must be looked up.
    /// </summary>
    public string? Token { get; }

    /// <summary>
    ///     Makes the browser keep a token. Does nothing outside of a request.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <param name="lifetime">How long the browser keeps it.</param>
    public void Remember(string token, TimeSpan lifetime);
}
