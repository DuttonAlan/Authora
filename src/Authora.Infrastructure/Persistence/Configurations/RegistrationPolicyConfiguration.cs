// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the registration policy, a table with at most one row.
/// </summary>
public sealed class RegistrationPolicyConfiguration : IEntityTypeConfiguration<RegistrationPolicy>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<RegistrationPolicy> builder)
    {
        builder.ToTable("registration_policy", Schemas.Identity, table =>
            table.HasCheckConstraint("ck_registration_policy_singleton", $"\"Id\" = '{RegistrationPolicy.SingletonId}'"));

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.CreatedAt)
            .IsRequired();
    }
}
