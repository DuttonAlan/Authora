// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Clients.RemoveLogo;

/// <summary>
///     The Service to remove the logo of an application.
/// </summary>
/// <param name="clientRepository">An Instance of a IClientRepository to find the Client.</param>
/// <param name="clientLogoRepository">An Instance of a IClientLogoRepository to delete the logo.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class RemoveClientLogoService(
    IClientRepository clientRepository,
    IClientLogoRepository clientLogoRepository,
    IAuditLog auditLog,
    ILogger<RemoveClientLogoService> logger)
{
    /// <summary>
    ///     Removes the logo. Removing a logo that is not set also succeeds.
    /// </summary>
    /// <param name="id">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the logo is removed.</returns>
    /// <exception cref="NotFoundException">Thrown when the Client does not exist.</exception>
    public async Task ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var client = await clientRepository.GetClientById(id, cancellationToken)
            ?? throw new NotFoundException($"Client '{id}' was not found.");

        var logo = await clientLogoRepository.GetLogo(client.Id, cancellationToken);

        if (logo is null)
        {
            return;
        }

        clientLogoRepository.RemoveLogo(logo);

        auditLog.Record(AuditEntry.ForClient(AuditEventTypes.Clients.Updated, client.Id, "Logo removed"));

        await clientLogoRepository.SaveChangesAsync(cancellationToken);

        logger.ClientLogoRemoved(client.Id, client.Name);
    }
}
