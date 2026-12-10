// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Email;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.EmailTemplates.Update;

/// <summary>
///     Represents the texts of an email. All four are replaced; a text that is null or empty keeps the built-in one.
///     Texts are plain text with placeholders such as <c>{{user.firstName}}</c>; HTML is shown as typed.
/// </summary>
/// <param name="Subject" example="Reset your {{productName}} password">The subject line, a single line.</param>
/// <param name="Intro" example="Hi {{user.firstName}}, to choose a new password, open this link within {{validFor}}:">The text before the link or code. Paragraphs are separated by an empty line.</param>
/// <param name="ButtonText" example="Choose a new password">The text of the button. Only for emails with a link.</param>
/// <param name="Outro" example="If you did not ask for this, ignore this email.">The text after the link or code.</param>
public sealed record UpdateEmailTemplateRequest(string? Subject, string? Intro, string? ButtonText, string? Outro)
{
    /// <summary>
    ///     Checks the texts against an email and sets them on a template.
    /// </summary>
    /// <param name="definition">The email.</param>
    /// <param name="template">The template to set the texts on.</param>
    /// <exception cref="DomainValidationException">
    ///     Thrown when a text has an unknown placeholder, is too long or has a line break where none is allowed, or a
    ///     button text is given for an email without a button.
    /// </exception>
    internal void ApplyTo(EmailDefinition definition, EmailTemplate template)
    {
        if (!definition.HasButton && EmailTemplate.Normalize(ButtonText) is not null)
        {
            throw new DomainValidationException($"The email '{definition.Slug}' has no button, so it has no button text.", nameof(ButtonText));
        }

        EmailText.EnsurePlaceholdersAreKnown(definition, Subject, "Subject", nameof(Subject));
        EmailText.EnsurePlaceholdersAreKnown(definition, Intro, "Intro", nameof(Intro));
        EmailText.EnsurePlaceholdersAreKnown(definition, ButtonText, "Button text", nameof(ButtonText));
        EmailText.EnsurePlaceholdersAreKnown(definition, Outro, "Outro", nameof(Outro));

        template.SetTexts(Subject, Intro, ButtonText, Outro);
    }
}
