// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Clients.SetPresentation;

/// <summary>
///     The Service to set the homepage, privacy policy and terms of service of an application.
/// </summary>
/// <param name="clientRepository">An Instance of a IClientRepository to change the Client.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class SetClientPresentationService(
    IClientRepository clientRepository,
    IAuditLog auditLog,
    ILogger<SetClientPresentationService> logger)
{
    /// <summary>
    ///     The longest link recorded in full in the audit log; three of them fit into its Details.
    /// </summary>
    private const int MaxAuditedLinkLength = 300;

    /// <summary>
    ///     Sets the links.
    /// </summary>
    /// <param name="id">Id of the Client.</param>
    /// <param name="request">The links.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the links are set.</returns>
    /// <exception cref="NotFoundException">Thrown when the Client does not exist.</exception>
    /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when a link is not an absolute HTTPS link.</exception>
    public async Task ExecuteAsync(Guid id, SetClientPresentationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var client = await clientRepository.GetClientById(id, cancellationToken)
            ?? throw new NotFoundException($"Client '{id}' was not found.");

        client.SetPresentationLinks(request.ClientUri, request.PolicyUri, request.TosUri);

        auditLog.Record(AuditEntry.ForClient(
            AuditEventTypes.Clients.Updated,
            client.Id,
            $"Homepage {Describe(client.ClientUri)}, privacy policy {Describe(client.PolicyUri)}, terms of service {Describe(client.TosUri)}"));

        await clientRepository.SaveChangesAsync(cancellationToken);

        logger.ClientPresentationSet(client.Id, client.Name);
    }

    private static string Describe(string? link)
    {
        return link switch
        {
            null => "none",
            { Length: <= MaxAuditedLinkLength } => $"'{link}'",
            _ => $"'{link[..MaxAuditedLinkLength]}…' (shortened)"
        };
    }
}
