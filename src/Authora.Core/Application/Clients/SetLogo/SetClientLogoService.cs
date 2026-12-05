// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Clients.SetLogo;

/// <summary>
///     The Service to set the logo of an application.
/// </summary>
/// <param name="clientRepository">An Instance of a IClientRepository to find the Client.</param>
/// <param name="clientLogoRepository">An Instance of a IClientLogoRepository to store the logo.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class SetClientLogoService(
    IClientRepository clientRepository,
    IClientLogoRepository clientLogoRepository,
    IAuditLog auditLog,
    ILogger<SetClientLogoService> logger)
{
    /// <summary>
    ///     Sets the logo, replacing the current one.
    /// </summary>
    /// <param name="id">Id of the Client.</param>
    /// <param name="request">The request with the image.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the logo is set.</returns>
    /// <exception cref="NotFoundException">Thrown when the Client does not exist.</exception>
    /// <exception cref="DomainValidationException">Thrown when the image is not valid Base64, too large or not a PNG, JPEG or WebP image.</exception>
    public async Task ExecuteAsync(Guid id, SetClientLogoRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        byte[] image;

        try
        {
            image = Convert.FromBase64String(request.Image);
        }
        catch (FormatException)
        {
            throw new DomainValidationException("The logo must be Base64-encoded.", nameof(request.Image));
        }

        var client = await clientRepository.GetClientById(id, cancellationToken)
            ?? throw new NotFoundException($"Client '{id}' was not found.");

        var logo = await clientLogoRepository.GetLogo(client.Id, cancellationToken);

        if (logo is null)
        {
            logo = ClientLogo.Create(client.Id, image);
            clientLogoRepository.AddLogo(logo);
        }
        else
        {
            logo.Replace(image);
        }

        auditLog.Record(AuditEntry.ForClient(
            AuditEventTypes.Clients.Updated,
            client.Id,
            string.Create(CultureInfo.InvariantCulture, $"Logo set: {logo.ContentType}, {image.Length} bytes")));

        await clientLogoRepository.SaveChangesAsync(cancellationToken);

        logger.ClientLogoSet(client.Id, client.Name, logo.ContentType, image.Length);
    }
}
