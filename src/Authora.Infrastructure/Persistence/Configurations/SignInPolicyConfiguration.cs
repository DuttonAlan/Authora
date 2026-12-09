// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the sign-in policy, a table with at most one row.
/// </summary>
public sealed class SignInPolicyConfiguration : IEntityTypeConfiguration<SignInPolicy>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<SignInPolicy> builder)
    {
        builder.ToTable("sign_in_policy", Schemas.Identity, table =>
            table.HasCheckConstraint("ck_sign_in_policy_singleton", $"\"Id\" = '{SignInPolicy.SingletonId}'"));

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Ignore(x => x.HasOwnMethod);

        builder.Property(x => x.CreatedAt)
            .IsRequired();
    }
}
