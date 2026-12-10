// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Telemetry;

namespace Authora.Core.Application.Email;

/// <summary>
///     What an email shows where the texts end: nothing, a button with a link, or a code.
/// </summary>
public enum EmailAction
{
    /// <summary>The email only informs.</summary>
    None = 0,

    /// <summary>A button and the plain link below it, both inserted by Authora.</summary>
    Link = 1,

    /// <summary>A code, inserted by Authora.</summary>
    Code = 2
}

/// <summary>
///     The texts of an email. They contain placeholders, see <see cref="EmailPlaceholders"/>.
/// </summary>
/// <param name="Subject" example="Reset your password">The subject line.</param>
/// <param name="Intro" example="Hello {{user.firstName}}, someone asked to reset the password of your account {{user.email}}.">The text before the link or code, with the greeting. Paragraphs are separated by an empty line.</param>
/// <param name="ButtonText" example="Choose a new password">The text of the button, or null for an email without a link.</param>
/// <param name="Outro" example="If you did not ask for this, ignore this email.">The text after the link or code.</param>
public sealed record EmailTexts(string Subject, string Intro, string? ButtonText, string Outro)
{
    /// <summary>
    ///     These texts with the ones a template overrides.
    /// </summary>
    /// <param name="template">The template, or null.</param>
    /// <returns>The texts that apply.</returns>
    public EmailTexts With(EmailTemplate? template)
    {
        if (template is null)
        {
            return this;
        }

        return new EmailTexts(
            template.Subject ?? Subject,
            template.Intro ?? Intro,
            ButtonText is null ? null : template.ButtonText ?? ButtonText,
            template.Outro ?? Outro);
    }
}

/// <summary>
///     An email Authora sends: its name in the Admin API, its built-in texts and the placeholders it offers.
/// </summary>
/// <param name="Type">The email.</param>
/// <param name="Slug">The name in the Admin API, e.g. <c>password-reset</c>.</param>
/// <param name="Name">The name shown in the admin interface.</param>
/// <param name="Description">When the email is sent.</param>
/// <param name="Purpose">The purpose for the metric <c>authora.email.sent</c>, see <see cref="AuthoraMetrics.EmailPurposes"/>.</param>
/// <param name="Action">What Authora inserts between the texts.</param>
/// <param name="Defaults">The built-in texts.</param>
/// <param name="Placeholders">The placeholders the texts can contain.</param>
public sealed record EmailDefinition(
    EmailType Type,
    string Slug,
    string Name,
    string Description,
    string Purpose,
    EmailAction Action,
    EmailTexts Defaults,
    IReadOnlyList<EmailPlaceholder> Placeholders)
{
    /// <summary>
    ///     Whether the email has a button, so a button text.
    /// </summary>
    public bool HasButton => Action == EmailAction.Link;

    /// <summary>
    ///     Whether the email offers a placeholder.
    /// </summary>
    /// <param name="name">The name of the placeholder.</param>
    /// <returns><see langword="true"/> if the texts may contain it.</returns>
    public bool Offers(string name) => Placeholders.Any(placeholder => string.Equals(placeholder.Name, name, StringComparison.Ordinal));
}

/// <summary>
///     The emails Authora sends, with their built-in English texts.
/// </summary>
/// <remarks>
///     The built-in texts use the same placeholders an administrator can, so they are rendered like any other template.
/// </remarks>
public static class EmailCatalog
{
    private const string Greeting = "Hello {{user.firstName}},\n\n";

    private static readonly EmailPlaceholder[] Common =
    [
        new(EmailPlaceholders.UserFirstName, "The first name of the recipient."),
        new(EmailPlaceholders.UserLastName, "The last name of the recipient."),
        new(EmailPlaceholders.UserEmail, "The email address of the account."),
        new(EmailPlaceholders.ProductName, "The product name of the Branding."),
        new(EmailPlaceholders.Issuer, "The address of Authora, e.g. https://auth.example.com.")
    ];

    private static readonly EmailPlaceholder ValidFor = new(EmailPlaceholders.ValidFor, "How long the link or code works, e.g. 30 minutes.");

    private static readonly IReadOnlyDictionary<EmailType, EmailDefinition> Definitions = new EmailDefinition[]
    {
        new(
            EmailType.PasswordReset,
            "password-reset",
            "Password reset",
            "The link to choose a new password, asked for with \"Forgot password?\" or sent by an administrator.",
            AuthoraMetrics.EmailPurposes.PasswordReset,
            EmailAction.Link,
            new EmailTexts(
                "Reset your password",
                Greeting + "someone asked to reset the password of your account {{user.email}}. To choose a new password, open this link within {{validFor}}:",
                "Choose a new password",
                "If you did not ask for this, ignore this email. Your password stays unchanged."),
            [.. Common, ValidFor]),
        new(
            EmailType.Invitation,
            "invitation",
            "Invitation",
            "The invitation of a new User to choose their password.",
            AuthoraMetrics.EmailPurposes.Invitation,
            EmailAction.Link,
            new EmailTexts(
                "Set up your account",
                Greeting + "an account was created for you at {{issuer}}. You sign in with {{user.email}}. To choose your password, open this link within {{validFor}}:",
                "Choose a password",
                "If you did not expect this email, ignore it."),
            [.. Common, ValidFor]),
        new(
            EmailType.InvitationWithoutPassword,
            "invitation-without-password",
            "Invitation without password",
            "The invitation to set up a way to sign in, when passwords are off or the account was used before.",
            AuthoraMetrics.EmailPurposes.Invitation,
            EmailAction.Link,
            new EmailTexts(
                "Set up your account",
                Greeting + "you have an account {{user.email}} at {{issuer}}. To set up how you sign in, open this link within {{validFor}}:",
                "Set up your account",
                "If you did not expect this email, ignore it."),
            [.. Common, ValidFor]),
        new(
            EmailType.EmailVerification,
            "email-verification",
            "Email verification",
            "The link to confirm an email address.",
            AuthoraMetrics.EmailPurposes.EmailVerification,
            EmailAction.Link,
            new EmailTexts(
                "Confirm your email address",
                Greeting + "please confirm that {{user.email}} is your email address by opening this link within {{validFor}}:",
                "Confirm email address",
                "If you did not create an account or change its email address, ignore this email."),
            [.. Common, ValidFor]),
        new(
            EmailType.PasswordChanged,
            "password-changed",
            "Password changed",
            "The notice that a User changed or added their password.",
            AuthoraMetrics.EmailPurposes.PasswordChanged,
            EmailAction.None,
            new EmailTexts(
                "Your password was changed",
                Greeting + "the password of your account {{user.email}} was changed on {{changedAt}}. You were signed out everywhere else, and applications will ask you to sign in again.",
                null,
                "If you did not change your password, contact your administrator right away."),
            [.. Common, new(EmailPlaceholders.ChangedAt, "When the password was changed, e.g. 2026-11-20 14:05 UTC.")]),
        new(
            EmailType.PasswordWasReset,
            "password-was-reset",
            "Password was reset",
            "The notice that the password was reset with a link.",
            AuthoraMetrics.EmailPurposes.PasswordWasReset,
            EmailAction.None,
            new EmailTexts(
                "Your password was reset",
                Greeting + "the password of your account {{user.email}} was reset with a link sent to this address on {{resetAt}}. You were signed out everywhere, and applications will ask you to sign in again.",
                null,
                "If you did not reset your password, contact your administrator right away."),
            [.. Common, new(EmailPlaceholders.ResetAt, "When the password was reset, e.g. 2026-11-20 14:05 UTC.")]),
        new(
            EmailType.EmailChanged,
            "email-changed",
            "Email changed",
            "The notice to the previous address that the email address of an account was changed.",
            AuthoraMetrics.EmailPurposes.EmailChanged,
            EmailAction.None,
            new EmailTexts(
                "Your email address was changed",
                Greeting + "the email address of your account was changed from {{oldEmail}} to {{user.email}} on {{changedAt}}. From now on, you sign in with the new address, and emails about your account go there.",
                null,
                "If you did not change your email address, contact your administrator right away."),
            [
                .. Common,
                new(EmailPlaceholders.OldEmail, "The previous email address, which this email is sent to."),
                new(EmailPlaceholders.ChangedAt, "When the email address was changed, e.g. 2026-11-20 14:05 UTC.")
            ]),
        new(
            EmailType.SignInCode,
            "sign-in-code",
            "Sign-in code",
            "The code to sign in, instead of a password or after it.",
            AuthoraMetrics.EmailPurposes.SignInCode,
            EmailAction.Code,
            new EmailTexts(
                "Your code to sign in",
                Greeting + "your code to sign in as {{user.email}} is:",
                null,
                "It works once, within {{validFor}}, in the browser where you asked for it. Never give this code to anyone. If you did not try to sign in, ignore this email."),
            [.. Common, ValidFor]),
        new(
            EmailType.Registration,
            "registration",
            "Registration",
            "The link to confirm a self-registration and create the account.",
            AuthoraMetrics.EmailPurposes.Registration,
            EmailAction.Link,
            new EmailTexts(
                "Confirm your email address to create your account",
                Greeting + "someone asked to create an account at {{issuer}} with {{user.email}}. To confirm that this is your email address and create the account, open this link within {{validFor}}:",
                "Create my account",
                "If you did not ask for an account, ignore this email. No account is created."),
            [.. Common, ValidFor]),
        new(
            EmailType.AlreadyRegistered,
            "already-registered",
            "Already registered",
            "Sent instead of the registration link when the address has an account already.",
            AuthoraMetrics.EmailPurposes.AlreadyRegistered,
            EmailAction.Link,
            new EmailTexts(
                "You already have an account",
                Greeting + "someone asked to create an account at {{issuer}} with {{user.email}}, but you already have one. Sign in with this address instead.\n\nIf you forgot your password, choose a new one at {{passwordResetLink}}.",
                "Sign in",
                "If you did not ask for an account, ignore this email. Nothing was changed."),
            [
                .. Common,
                new(EmailPlaceholders.PasswordResetLink, "The link to the \"Forgot password?\" page. Empty when passwords are off; a paragraph with it is then left out.", Optional: true)
            ]),
        new(
            EmailType.AccountApproved,
            "account-approved",
            "Account approved",
            "The notice that an administrator approved a self-registered account.",
            AuthoraMetrics.EmailPurposes.AccountApproved,
            EmailAction.Link,
            new EmailTexts(
                "Your account was approved",
                Greeting + "an administrator approved your account {{user.email}} at {{issuer}}. You can sign in now:",
                "Sign in",
                "If you did not create an account, contact the administrator."),
            [.. Common])
    }.ToDictionary(definition => definition.Type);

    /// <summary>
    ///     All emails, in the order of <see cref="EmailType"/>.
    /// </summary>
    public static IReadOnlyList<EmailDefinition> All { get; } = [.. Definitions.Values.OrderBy(definition => definition.Type)];

    /// <summary>
    ///     Gets the definition of an email.
    /// </summary>
    /// <param name="type">The email.</param>
    /// <returns>The definition.</returns>
    public static EmailDefinition Get(EmailType type) => Definitions[type];

    /// <summary>
    ///     Finds an email by its name in the Admin API.
    /// </summary>
    /// <param name="slug">The name, e.g. <c>password-reset</c>.</param>
    /// <returns>The definition, or null if there is no such email.</returns>
    public static EmailDefinition? Find(string? slug)
        => All.FirstOrDefault(definition => string.Equals(definition.Slug, slug, StringComparison.Ordinal));
}
