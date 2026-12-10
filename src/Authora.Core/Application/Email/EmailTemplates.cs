// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;
using System.Net;
using System.Text;

using Authora.Core.Domain.Entities;
using Authora.Core.Telemetry;

namespace Authora.Core.Application.Email;

/// <summary>
///     The emails Authora sends, each as plain text and HTML with the same content.
/// </summary>
/// <remarks>
///     Every value in the HTML version is HTML encoded, so a name like <c>&lt;b&gt;</c> is shown as typed. Links must
///     be absolute HTTP(S) URLs, e.g. built from the Issuer.
/// </remarks>
public static class EmailTemplates
{
    /// <summary>
    ///     The email with a link to choose a new password.
    /// </summary>
    /// <param name="user">The User who asked for the reset.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <returns>The email to send to the User.</returns>
    /// <exception cref="ArgumentException">Thrown when the link is not an absolute HTTP(S) URL.</exception>
    public static EmailMessage PasswordReset(User user, Uri link, TimeSpan validFor)
    {
        return Build(
            user,
            link,
            subject: "Reset your password",
            intro: $"someone asked to reset the password of your account {user?.Email}. To choose a new password, open "
                + $"this link within {FormatDuration(validFor)}:",
            buttonText: "Choose a new password",
            outro: "If you did not ask for this, ignore this email. Your password stays unchanged.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.PasswordReset
        };
    }

    /// <summary>
    ///     The email that invites a new User to choose their password.
    /// </summary>
    /// <param name="user">The invited User.</param>
    /// <param name="issuer">The address of Authora, so the User knows what the account is for.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <param name="withPassword">Whether the User chooses a password, or sets up another way to sign in.</param>
    /// <returns>The email to send to the User.</returns>
    /// <exception cref="ArgumentException">Thrown when the link is not an absolute HTTP(S) URL.</exception>
    public static EmailMessage Invitation(User user, string issuer, Uri link, TimeSpan validFor, bool withPassword = true)
    {
        return Build(
            user,
            link,
            subject: "Set up your account",
            intro: withPassword
                ? $"an account was created for you at {issuer}. You sign in with {user?.Email}. To choose your password, "
                    + $"open this link within {FormatDuration(validFor)}:"
                : $"you have an account {user?.Email} at {issuer}. To set up how you sign in, open this link within "
                    + $"{FormatDuration(validFor)}:",
            buttonText: withPassword ? "Choose a password" : "Set up your account",
            outro: "If you did not expect this email, ignore it.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.Invitation
        };
    }

    /// <summary>
    ///     The email with a link to confirm the User's address.
    /// </summary>
    /// <param name="user">The User whose address is confirmed, with that address.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <returns>The email to send to the User.</returns>
    /// <exception cref="ArgumentException">Thrown when the link is not an absolute HTTP(S) URL.</exception>
    public static EmailMessage EmailVerification(User user, Uri link, TimeSpan validFor)
    {
        return Build(
            user,
            link,
            subject: "Confirm your email address",
            intro: $"please confirm that {user?.Email} is your email address by opening this link within "
                + $"{FormatDuration(validFor)}:",
            buttonText: "Confirm email address",
            outro: "If you did not create an account or change its email address, ignore this email.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.EmailVerification
        };
    }

    /// <summary>
    ///     The email that tells a User that their password was changed, so they notice if someone else did it.
    /// </summary>
    /// <param name="user">The User whose password was changed.</param>
    /// <param name="changedAt">When the password was changed (UTC).</param>
    /// <returns>The email to send to the User.</returns>
    public static EmailMessage PasswordChanged(User user, DateTime changedAt)
    {
        return Build(
            user,
            link: null,
            subject: "Your password was changed",
            intro: $"the password of your account {user?.Email} was changed on "
                + $"{changedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC. You were signed out "
                + "everywhere else, and applications will ask you to sign in again.",
            buttonText: null,
            outro: "If you did not change your password, contact your administrator right away.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.PasswordChanged
        };
    }

    /// <summary>
    ///     The email that tells a User that their password was reset with a link, so they notice if someone else did it.
    /// </summary>
    /// <param name="user">The User whose password was reset.</param>
    /// <param name="resetAt">When the password was reset (UTC).</param>
    /// <returns>The email to send to the User.</returns>
    public static EmailMessage PasswordWasReset(User user, DateTime resetAt)
    {
        return Build(
            user,
            link: null,
            subject: "Your password was reset",
            intro: $"the password of your account {user?.Email} was reset with a link sent to this address on "
                + $"{resetAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC. You were signed out "
                + "everywhere, and applications will ask you to sign in again.",
            buttonText: null,
            outro: "If you did not reset your password, contact your administrator right away.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.PasswordWasReset
        };
    }

    /// <summary>
    ///     The email to the previous address of a User that tells them their Email was changed, so they notice if
    ///     someone else did it.
    /// </summary>
    /// <param name="user">The User, with the new address.</param>
    /// <param name="oldEmail">The previous address, which the email is sent to.</param>
    /// <param name="changedAt">When the Email was changed (UTC).</param>
    /// <returns>The email to send to the previous address.</returns>
    public static EmailMessage EmailChanged(User user, string oldEmail, DateTime changedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(oldEmail);

        var message = Build(
            user,
            link: null,
            subject: "Your email address was changed",
            intro: $"the email address of your account was changed from {oldEmail} to {user?.Email} on "
                + $"{changedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC. From now on, you sign "
                + "in with the new address, and emails about your account go there.",
            buttonText: null,
            outro: "If you did not change your email address, contact your administrator right away.");

        return message with { ToAddress = oldEmail, Purpose = AuthoraMetrics.EmailPurposes.EmailChanged };
    }

    /// <summary>
    ///     Creates the email with a code to sign in. It has no link, so nothing in it can be clicked by mistake.
    /// </summary>
    /// <param name="user">The User who signs in.</param>
    /// <param name="code">The code.</param>
    /// <param name="validFor">How long the code works.</param>
    /// <returns>The email.</returns>
    public static EmailMessage SignInCode(User user, string code, TimeSpan validFor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        return Build(
            user,
            link: null,
            subject: "Your code to sign in",
            intro: $"your code to sign in as {user?.Email} is {code}. It works once, within {FormatDuration(validFor)}, "
                + "in the browser where you asked for it.",
            buttonText: null,
            outro: "Never give this code to anyone. If you did not try to sign in, ignore this email.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.SignInCode
        };
    }

    /// <summary>
    ///     The email with a link to confirm a self-registration and create the account.
    /// </summary>
    /// <param name="request">The registration, with the address and the Name entered.</param>
    /// <param name="issuer">The address of Authora, so the person knows what the account is for.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <returns>The email to send to the address of the registration.</returns>
    /// <exception cref="ArgumentException">Thrown when the link is not an absolute HTTP(S) URL.</exception>
    public static EmailMessage Registration(PendingRegistration request, string issuer, Uri link, TimeSpan validFor)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Build(
            request.Email,
            request.FirstName,
            request.LastName,
            link,
            subject: "Confirm your email address to create your account",
            intro: $"someone asked to create an account at {issuer} with {request.Email}. To confirm that this is your "
                + $"email address and create the account, open this link within {FormatDuration(validFor)}:",
            buttonText: "Create my account",
            outro: "If you did not ask for an account, ignore this email. No account is created.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.Registration
        };
    }

    /// <summary>
    ///     The email to the address of a registration that an account with it exists already. It replaces the
    ///     confirmation link, so the registration page does not reveal which addresses have an account.
    /// </summary>
    /// <param name="user">The User who has the address.</param>
    /// <param name="issuer">The address of Authora.</param>
    /// <param name="signInLink">The link to the sign-in page.</param>
    /// <param name="resetLink">The link to the "Forgot password?" page, or null if it is not offered.</param>
    /// <returns>The email to send to the User.</returns>
    /// <exception cref="ArgumentException">Thrown when a link is not an absolute HTTP(S) URL.</exception>
    public static EmailMessage AlreadyRegistered(User user, string issuer, Uri signInLink, Uri? resetLink)
    {
        EnsureHttpLink(resetLink);

        var forgot = resetLink is null
            ? string.Empty
            : $" If you forgot your password, choose a new one at {resetLink.AbsoluteUri}.";

        return Build(
            user,
            signInLink,
            subject: "You already have an account",
            intro: $"someone asked to create an account at {issuer} with {user?.Email}, but you already have one. "
                + $"Sign in with this address instead.{forgot}",
            buttonText: "Sign in",
            outro: "If you did not ask for an account, ignore this email. Nothing was changed.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.AlreadyRegistered
        };
    }

    /// <summary>
    ///     The email that tells a self-registered User that an administrator approved their account.
    /// </summary>
    /// <param name="user">The approved User.</param>
    /// <param name="issuer">The address of Authora.</param>
    /// <param name="signInLink">The link to the sign-in page.</param>
    /// <returns>The email to send to the User.</returns>
    /// <exception cref="ArgumentException">Thrown when the link is not an absolute HTTP(S) URL.</exception>
    public static EmailMessage AccountApproved(User user, string issuer, Uri signInLink)
    {
        return Build(
            user,
            signInLink,
            subject: "Your account was approved",
            intro: $"an administrator approved your account {user?.Email} at {issuer}. You can sign in now:",
            buttonText: "Sign in",
            outro: "If you did not create an account, contact the administrator.") with
        {
            Purpose = AuthoraMetrics.EmailPurposes.AccountApproved
        };
    }

    /// <summary>
    ///     Formats a duration for an email, e.g. <c>30 minutes</c>, <c>24 hours</c> or <c>7 days</c>.
    /// </summary>
    /// <param name="duration">The duration, at least one minute.</param>
    /// <returns>The duration in days from two whole days on, in hours if it is a multiple of an hour, otherwise in minutes.</returns>
    public static string FormatDuration(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.FromMinutes(1));

        if (duration.Ticks % TimeSpan.TicksPerDay == 0 && duration.Days > 1)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{duration.Days} days");
        }

        if (duration.Ticks % TimeSpan.TicksPerHour == 0)
        {
            var hours = (long)duration.TotalHours;

            return string.Create(CultureInfo.InvariantCulture, $"{hours} {(hours == 1 ? "hour" : "hours")}");
        }

        var minutes = (long)duration.TotalMinutes;

        return string.Create(CultureInfo.InvariantCulture, $"{minutes} {(minutes == 1 ? "minute" : "minutes")}");
    }

    // Without a link, the email only informs and has no button.
    private static EmailMessage Build(User? user, Uri? link, string subject, string intro, string? buttonText, string outro)
    {
        ArgumentNullException.ThrowIfNull(user);

        return Build(user.Email, user.FirstName, user.LastName, link, subject, intro, buttonText, outro);
    }

    private static void EnsureHttpLink(Uri? link)
    {
        if (link is not null
            && (!link.IsAbsoluteUri || (link.Scheme != Uri.UriSchemeHttps && link.Scheme != Uri.UriSchemeHttp)))
        {
            throw new ArgumentException("The link must be an absolute HTTP(S) URL.", nameof(link));
        }
    }

    private static EmailMessage Build(
        string toAddress,
        string firstName,
        string lastName,
        Uri? link,
        string subject,
        string intro,
        string? buttonText,
        string outro)
    {
        EnsureHttpLink(link);

        var greeting = $"Hello {firstName},";
        var url = link?.AbsoluteUri;

        var text = new StringBuilder()
            .Append(greeting).Append("\r\n\r\n")
            .Append(intro).Append("\r\n\r\n");

        if (url is not null)
        {
            text.Append(url).Append("\r\n\r\n");
        }

        text.Append(outro).Append("\r\n");

        var html = new StringBuilder()
            .Append("<!DOCTYPE html>\r\n")
            .Append("<html lang=\"en\">\r\n<head>\r\n<meta charset=\"utf-8\">\r\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\r\n")
            .Append("<title>").Append(Encode(subject)).Append("</title>\r\n</head>\r\n")
            .Append("<body style=\"margin:0;padding:24px;background:#f5f5f7;font-family:-apple-system,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:#1d1d1f;\">\r\n")
            .Append("<div style=\"max-width:560px;margin:0 auto;padding:32px;background:#ffffff;border-radius:8px;line-height:1.5;\">\r\n")
            .Append("<p>").Append(Encode(greeting)).Append("</p>\r\n")
            .Append("<p>").Append(Encode(intro)).Append("</p>\r\n");

        if (url is not null)
        {
            html.Append("<p><a href=\"").Append(Encode(url))
                .Append("\" style=\"display:inline-block;padding:10px 20px;background:#2563eb;color:#ffffff;text-decoration:none;border-radius:6px;\">")
                .Append(Encode(buttonText ?? url)).Append("</a></p>\r\n")
                .Append("<p style=\"font-size:13px;color:#6e6e73;word-break:break-all;\">").Append(Encode(url)).Append("</p>\r\n");
        }

        html.Append("<p>").Append(Encode(outro)).Append("</p>\r\n")
            .Append("</div>\r\n</body>\r\n</html>\r\n");

        return new EmailMessage(toAddress, $"{firstName} {lastName}", subject, text.ToString(), html.ToString());
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
