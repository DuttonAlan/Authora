// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the texts administrators chose for the emails, one row per email type and
///     language.
/// </summary>
public sealed class EmailTemplateConfiguration : IEntityTypeConfiguration<EmailTemplate>
{
    /// <summary>
    ///     Maximum length of the name of an email type.
    /// </summary>
    private const int TypeMaxLength = 50;

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<EmailTemplate> builder)
    {
        builder.ToTable("email_templates", Schemas.Identity);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        // By name, so the stored rows do not depend on the order of the enum.
        builder.Property(x => x.Type)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(TypeMaxLength);

        builder.Property(x => x.Language)
            .IsRequired()
            .HasMaxLength(EmailTemplate.LanguageMaxLength);

        builder.Property(x => x.Subject)
            .HasMaxLength(EmailTemplate.SubjectMaxLength);

        builder.Property(x => x.Intro)
            .HasMaxLength(EmailTemplate.ParagraphsMaxLength);

        builder.Property(x => x.ButtonText)
            .HasMaxLength(EmailTemplate.ButtonTextMaxLength);

        builder.Property(x => x.Outro)
            .HasMaxLength(EmailTemplate.ParagraphsMaxLength);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.HasIndex(x => new { x.Type, x.Language })
            .IsUnique();

        // Two administrators saving the same email at once: EF writes only the changed texts, so without a token the
        // result would mix both requests. With the PostgreSQL row version, the later save fails with a conflict (409)
        // instead. Two first saves of the same email conflict through the unique index.
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();
    }
}
