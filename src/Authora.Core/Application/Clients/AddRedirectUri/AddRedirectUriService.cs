// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.AdminUi;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Clients.AddRedirectUri;

/// <summary>
///     The Service to register a Redirect URI for a Client.
/// </summary>
/// <param name="clientRepository">An Instance of a IClientRepository to change the Client.</param>
/// <param name="oauthOptions">The OAuth settings with the Issuer, from which the admin interface's Redirect URI is built.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class AddRedirectUriService(
    IClientRepository clientRepository,
    IOptions<OAuthOptions> oauthOptions,
    IAuditLog auditLog,
    ILogger<AddRedirectUriService> logger)
{
    /// <summary>
    ///     Registers a Redirect URI for a Client. Does nothing if the URI is already registered.
    /// </summary>
    /// <param name="id">Id of the Client.</param>
    /// <param name="request">The request with the Redirect URI.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the Redirect URI is registered.</returns>
    /// <exception cref="NotFoundException">Thrown when the Client does not exist.</exception>
    /// <exception cref="ArgumentException">Thrown when the URI is not a valid Redirect URI.</exception>
    /// <exception cref="ConflictException">
    ///     Thrown when the Client is first-party, or the URI is that of the admin interface and the Client requires DPoP.
    /// </exception>
    public async Task ExecuteAsync(
        Guid id,
        AddRedirectUriRequest request,
        CancellationToken cancellationToken = default)
    {
        var isAdminUiRedirectUri = string.Equals(
            request.Uri,
            AdminUiOptions.GetRedirectUri(oauthOptions.Value.Issuer),
            StringComparison.Ordinal);

        // The same lock as requiring DPoP in UpdateClientService, taken before loading: otherwise both could pass their
        // checks at the same time and save a Client of the admin interface that requires DPoP.
        await using var transaction = isAdminUiRedirectUri
            ? await clientRepository.BeginSettingsChangeAsync(id, cancellationToken)
            : null;

        var client = await clientRepository.GetClientById(id, cancellationToken)
            ?? throw new NotFoundException($"Client '{id}' was not found.");

        if (client.IsRedirectUriAllowed(request.Uri))
        {
            return;
        }

        // A first-party Client gets codes without asking the User, so a new Redirect URI would send them anywhere
        // without a click. Marking it as third-party first needs the Permission to manage first-party Clients.
        if (client.IsFirstParty)
        {
            throw new ConflictException(
                $"Client '{id}' is first-party, so no Redirect URI can be added. Mark it as third-party first.");
        }

        // The Client would become the Client of the admin interface, which sends no DPoP proofs, see UpdateClientService.
        if (isAdminUiRedirectUri && client.RequiresDpop && client.Type == ClientType.Public)
        {
            throw new ConflictException(
                $"Client '{id}' requires DPoP, so it cannot have the Redirect URI of the admin interface, which sends no DPoP proofs.");
        }

        client.AddRedirectUri(request.Uri);
        auditLog.Record(AuditEntry.ForClient(AuditEventTypes.Clients.RedirectUriAdded, client.Id, request.Uri));

        await clientRepository.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        logger.RedirectUriAdded(client.Id, request.Uri);
    }
}
