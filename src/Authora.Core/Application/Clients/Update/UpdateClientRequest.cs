// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Clients.Update;

/// <summary>
///     Represents the request to update a Client. The Type of a Client cannot be changed.
/// </summary>
/// <param name="Name" example="Shop Web App">New Display Name of the Client, or null to leave it unchanged.</param>
/// <param name="GrantTypes" example="[&quot;authorization_code&quot;, &quot;refresh_token&quot;]">New allowed Grant Types (authorization_code, refresh_token, client_credentials), or null to leave them unchanged. refresh_token requires authorization_code; client_credentials is only for Confidential Clients.</param>
/// <param name="AccessTokenTTL" example="3600">New lifetime of Access Tokens in seconds (at most 86400), or null to leave it unchanged.</param>
/// <param name="RefreshTokenTTL" example="86400">New lifetime of Refresh Tokens in seconds (at most 7776000), or null to leave it unchanged. Must be greater than the Access Token TTL.</param>
/// <param name="BackchannelLogoutUri" example="https://shop.example.com/backchannel-logout">New Back-Channel Logout URI (absolute, HTTPS, without fragment), an empty string to remove it, or null to leave it unchanged.</param>
/// <param name="BackchannelLogoutSessionRequired" example="false">Whether the Client requires the sid claim in Logout Tokens, or null to leave it unchanged. Authora always sends sid.</param>
/// <param name="ResourceIdentifier" example="https://api.example.com">New Resource Identifier (RFC 8707), which makes the Client an API (absolute URI, HTTPS, without query or fragment, unique, not {Issuer}/api; Confidential Clients only), an empty string to remove it, or null to leave it unchanged. Removing it also removes RequiresResourceIndicator.</param>
/// <param name="RequiresResourceIndicator" example="false">Whether Access Tokens are only meant for the API if the resource parameter named it, or null to leave it unchanged. Requires a Resource Identifier.</param>
/// <param name="AccessTokenFormat" example="Jwt">Format of the Access Tokens the API receives (Opaque or Jwt, RFC 9068), or null to leave it unchanged. Jwt requires a Resource Identifier, and applies only to tokens meant for exactly this API. Removing the Resource Identifier resets it to Opaque.</param>
/// <param name="MaxAccessTokenLifetime" example="900">Longest lifetime in seconds of a JWT Access Token for the API (at most 86400), which caps the Access Token lifetime of the requesting Client, or null to leave it unchanged. Requires a Resource Identifier. Removing the Resource Identifier resets it to 900.</param>
/// <param name="RequiresPushedAuthorizationRequests" example="false">Whether the Client must push its authorization requests to POST /oauth/par (RFC 9126) and send only the request_uri to /oauth/authorize, or null to leave it unchanged.</param>
/// <param name="RequiresDpop" example="false">Whether every token request of the Client must carry a DPoP proof (RFC 9449), so all its Access Tokens are bound to its key, or null to leave it unchanged. Requests without a proof are rejected with invalid_dpop_proof.</param>
public sealed record UpdateClientRequest(
    [StringLength(Client.NameMaxLength, MinimumLength = 1)] string? Name,
    IReadOnlyList<string>? GrantTypes,
    [Range(1, Client.MaxAccessTokenTTL)] int? AccessTokenTTL,
    [Range(1, Client.MaxRefreshTokenTTL)] int? RefreshTokenTTL,
    [StringLength(Client.BackchannelLogoutUriMaxLength)] string? BackchannelLogoutUri = null,
    bool? BackchannelLogoutSessionRequired = null,
    [StringLength(Client.ResourceIdentifierMaxLength)] string? ResourceIdentifier = null,
    bool? RequiresResourceIndicator = null,
    AccessTokenFormat? AccessTokenFormat = null,
    [Range(1, Client.MaxAccessTokenTTL)] int? MaxAccessTokenLifetime = null,
    bool? RequiresPushedAuthorizationRequests = null,
    bool? RequiresDpop = null);
