// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.OAuth;

/// <summary>
///     Log messages of the OAuth endpoints. Codes, tokens and Secrets are never logged, only their Ids.
/// </summary>
internal static partial class OAuthLog
{
    [LoggerMessage(EventId = 6001, Level = LogLevel.Information, Message = "Authorization Code {AuthorizationCodeId} was issued to Client {ClientId} for User {UserId} with Scopes '{Scope}'.")]
    public static partial void AuthorizationCodeIssued(this ILogger logger, Guid authorizationCodeId, Guid clientId, Guid userId, string scope);

    [LoggerMessage(EventId = 6002, Level = LogLevel.Information, Message = "Grant {GrantId} was created for Client {ClientId} and User {UserId} from Authorization Code {AuthorizationCodeId}. The Access Token is meant for '{Audience}'.")]
    public static partial void GrantCreated(this ILogger logger, Guid grantId, Guid clientId, Guid userId, Guid authorizationCodeId, string audience);

    [LoggerMessage(EventId = 6003, Level = LogLevel.Information, Message = "Tokens of Grant {GrantId} were refreshed for Client {ClientId}. The Access Token is meant for '{Audience}'.")]
    public static partial void TokensRefreshed(this ILogger logger, Guid grantId, Guid clientId, string audience);

    [LoggerMessage(EventId = 6004, Level = LogLevel.Warning, Message = "Authorization Code {AuthorizationCodeId} was used more than once. {RevokedGrants} Grant(s) issued from it were revoked.")]
    public static partial void AuthorizationCodeReused(this ILogger logger, Guid authorizationCodeId, int revokedGrants);

    [LoggerMessage(EventId = 6005, Level = LogLevel.Warning, Message = "Refresh Token {RefreshTokenId} of Grant {GrantId} was used more than once. The Grant was revoked.")]
    public static partial void RefreshTokenReused(this ILogger logger, Guid refreshTokenId, Guid grantId);

    [LoggerMessage(EventId = 6006, Level = LogLevel.Warning, Message = "Client {ClientId} presented a code or token that was issued to Client {OwnerClientId}.")]
    public static partial void TokenOfOtherClient(this ILogger logger, Guid clientId, Guid ownerClientId);

    [LoggerMessage(EventId = 6007, Level = LogLevel.Warning, Message = "Authentication of Client {ClientId} failed: {Reason}")]
    public static partial void ClientAuthenticationFailed(this ILogger logger, string clientId, string reason);

    [LoggerMessage(EventId = 6008, Level = LogLevel.Information, Message = "Access Token {AccessTokenId} was revoked by Client {ClientId}.")]
    public static partial void AccessTokenRevoked(this ILogger logger, Guid accessTokenId, Guid clientId);

    [LoggerMessage(EventId = 6009, Level = LogLevel.Information, Message = "Grant {GrantId} was revoked by Client {ClientId} through one of its Refresh Tokens.")]
    public static partial void GrantRevokedByClient(this ILogger logger, Guid grantId, Guid clientId);

    [LoggerMessage(EventId = 6010, Level = LogLevel.Information, Message = "Grant {GrantId} was revoked, because User {UserId} can no longer use it.")]
    public static partial void GrantRevokedForUser(this ILogger logger, Guid grantId, Guid userId);

    [LoggerMessage(EventId = 6011, Level = LogLevel.Information, Message = "Authorization request of Client {ClientId} was rejected: {Error}.")]
    public static partial void AuthorizationRequestRejected(this ILogger logger, string clientId, string error);

    [LoggerMessage(EventId = 6012, Level = LogLevel.Information, Message = "Grant {GrantId} was revoked, because Client {ClientId} was disabled while it was created.")]
    public static partial void GrantRevokedForDisabledClient(this ILogger logger, Guid grantId, Guid clientId);

    [LoggerMessage(EventId = 6013, Level = LogLevel.Information, Message = "Logout request of Client {ClientId} was rejected: {Error}")]
    public static partial void EndSessionRequestRejected(this ILogger logger, string clientId, string error);

    [LoggerMessage(EventId = 6014, Level = LogLevel.Information, Message = "Grant {GrantId} with an Access Token was created for Client {ClientId} itself (client_credentials) with Scopes '{Scope}', meant for '{Audience}'.")]
    public static partial void ClientCredentialsTokenIssued(this ILogger logger, Guid grantId, Guid clientId, string scope, string audience);

    [LoggerMessage(EventId = 6015, Level = LogLevel.Information, Message = "Authorization Code {CodeId} was rejected, because its Session {SessionId} has ended.")]
    public static partial void AuthorizationCodeOfEndedSession(this ILogger logger, Guid codeId, Guid sessionId);

    [LoggerMessage(EventId = 6016, Level = LogLevel.Information, Message = "Grant {GrantId} was revoked, because User {UserId} revoked the Consent for Client {ClientId} while it was created.")]
    public static partial void GrantRevokedForRevokedConsent(this ILogger logger, Guid grantId, Guid clientId, Guid userId);

    [LoggerMessage(EventId = 6017, Level = LogLevel.Information, Message = "Authorization request of Client {ClientId} requires multi-factor authentication, which the Session of User {UserId} lacks: {Requirement}.")]
    public static partial void MfaRequired(this ILogger logger, Guid clientId, Guid userId, Authorize.AuthenticationRequirement requirement);

    [LoggerMessage(EventId = 6018, Level = LogLevel.Information, Message = "Authorization request of Client {ClientId} asks for acr {Acr}, so User {UserId} is asked for another factor.")]
    public static partial void AcrStepUpRequested(this ILogger logger, Guid clientId, Guid userId, string acr);

    [LoggerMessage(EventId = 6019, Level = LogLevel.Information, Message = "Authorization Code {CodeId} was rejected, because Client {ClientId} requires multi-factor authentication and the code was issued without it.")]
    public static partial void AuthorizationCodeWithoutMfa(this ILogger logger, Guid codeId, Guid clientId);

    [LoggerMessage(EventId = 6020, Level = LogLevel.Information, Message = "Request of Client {ClientId} was rejected with invalid_target for the resource '{Resource}': {Reason}")]
    public static partial void ResourceRejected(this ILogger logger, Guid clientId, string resource, string reason);

    [LoggerMessage(EventId = 6021, Level = LogLevel.Information, Message = "Pushed authorization request {PushedRequestId} of Client {ClientId} was stored. Its request_uri expires at {ExpiresAt:O}.")]
    public static partial void PushedAuthorizationRequestStored(this ILogger logger, Guid pushedRequestId, Guid clientId, DateTime expiresAt);

    [LoggerMessage(EventId = 6022, Level = LogLevel.Information, Message = "Pushed authorization request of Client {ClientId} was rejected: {Error}.")]
    public static partial void PushedAuthorizationRequestRejected(this ILogger logger, string clientId, string error);

    [LoggerMessage(EventId = 6023, Level = LogLevel.Information, Message = "Authorization request of Client {ClientId} was rejected, because its request_uri {Reason}.")]
    public static partial void RequestUriRejected(this ILogger logger, string clientId, string reason);

    [LoggerMessage(EventId = 6024, Level = LogLevel.Information, Message = "Grant {GrantId} was revoked, because Client {ClientId} requires multi-factor authentication and the User signed in without it.")]
    public static partial void GrantRevokedForMissingMfa(this ILogger logger, Guid grantId, Guid clientId);
}
