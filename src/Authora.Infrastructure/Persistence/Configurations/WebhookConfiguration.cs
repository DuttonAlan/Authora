// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of webhooks in the <c>audit</c> schema.
/// </summary>
public sealed class WebhookConfiguration : IEntityTypeConfiguration<Webhook>
{
    /// <summary>
    ///     Name of the table in the <c>audit</c> schema.
    /// </summary>
    internal const string TableName = "webhooks";

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Webhook> builder)
    {
        builder.ToTable(TableName, Schemas.Audit);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(Webhook.NameMaxLength);

        builder.Property(x => x.Url)
            .IsRequired()
            .HasMaxLength(Webhook.UrlMaxLength);

        // A text[] column; the filters are never searched by value.
        builder.Property(x => x.EventTypes)
            .IsRequired();

        // Encrypted with Data Protection, see IWebhookSecretProtector; never the plain-text secret.
        builder.Property(x => x.ProtectedSecret)
            .IsRequired();

        builder.Property(x => x.PreviousProtectedSecret);

        // Instances deliver in parallel and each saves the failure count of the webhooks it handled: a save based on an older
        // count fails instead of overwriting the other one, see WebhookDeliverer. The PostgreSQL row version is the token.
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();
    }
}
