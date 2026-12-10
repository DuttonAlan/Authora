// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Email;

/// <summary>
///     What goes into one email: the recipient, the values of its placeholders and the link or code. Turned into an
///     <see cref="EmailMessage"/> by the <see cref="EmailComposer"/>. Create it with <see cref="EmailContents"/>.
/// </summary>
/// <param name="Type">The email.</param>
/// <param name="ToAddress">The address of the recipient.</param>
/// <param name="FirstName">The first name of the recipient.</param>
/// <param name="LastName">The last name of the recipient.</param>
/// <param name="Values">
///     The values of the placeholders of this email, without <see cref="EmailPlaceholders.ProductName"/> and
///     <see cref="EmailPlaceholders.Issuer"/>, which the composer adds. Null for an empty optional placeholder.
/// </param>
/// <param name="Link">The link of the button, for an email with <see cref="EmailAction.Link"/>.</param>
/// <param name="Code">The code, for an email with <see cref="EmailAction.Code"/>.</param>
public sealed record EmailContent(
    EmailType Type,
    string ToAddress,
    string FirstName,
    string LastName,
    IReadOnlyDictionary<string, string?> Values,
    Uri? Link = null,
    string? Code = null);

/// <summary>
///     Builds the <see cref="EmailContent"/> of each email Authora sends.
/// </summary>
/// <remarks>
///     Links must be absolute HTTP(S) URLs, e.g. built from the Issuer.
/// </remarks>
public static class EmailContents
{
    /// <summary>
    ///     The email with a link to choose a new password.
    /// </summary>
    /// <param name="user">The User who asked for the reset.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <returns>The content.</returns>
    public static EmailContent PasswordReset(User user, Uri link, TimeSpan validFor)
        => ForUser(EmailType.PasswordReset, user, link, (EmailPlaceholders.ValidFor, EmailFormat.Duration(validFor)));

    /// <summary>
    ///     The email that invites a User to choose their password, or to set up another way to sign in.
    /// </summary>
    /// <param name="user">The invited User.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <param name="withPassword">Whether the User chooses a password, or sets up another way to sign in.</param>
    /// <returns>The content.</returns>
    public static EmailContent Invitation(User user, Uri link, TimeSpan validFor, bool withPassword = true)
        => ForUser(
            withPassword ? EmailType.Invitation : EmailType.InvitationWithoutPassword,
            user,
            link,
            (EmailPlaceholders.ValidFor, EmailFormat.Duration(validFor)));

    /// <summary>
    ///     The email with a link to confirm the User's address.
    /// </summary>
    /// <param name="user">The User whose address is confirmed, with that address.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <returns>The content.</returns>
    public static EmailContent EmailVerification(User user, Uri link, TimeSpan validFor)
        => ForUser(EmailType.EmailVerification, user, link, (EmailPlaceholders.ValidFor, EmailFormat.Duration(validFor)));

    /// <summary>
    ///     The email that tells a User that their password was changed, so they notice if someone else did it.
    /// </summary>
    /// <param name="user">The User whose password was changed.</param>
    /// <param name="changedAt">When the password was changed (UTC).</param>
    /// <returns>The content.</returns>
    public static EmailContent PasswordChanged(User user, DateTime changedAt)
        => ForUser(EmailType.PasswordChanged, user, link: null, (EmailPlaceholders.ChangedAt, EmailFormat.Time(changedAt)));

    /// <summary>
    ///     The email that tells a User that their password was reset with a link, so they notice if someone else did it.
    /// </summary>
    /// <param name="user">The User whose password was reset.</param>
    /// <param name="resetAt">When the password was reset (UTC).</param>
    /// <returns>The content.</returns>
    public static EmailContent PasswordWasReset(User user, DateTime resetAt)
        => ForUser(EmailType.PasswordWasReset, user, link: null, (EmailPlaceholders.ResetAt, EmailFormat.Time(resetAt)));

    /// <summary>
    ///     The email to the previous address of a User that tells them their Email was changed.
    /// </summary>
    /// <param name="user">The User, with the new address.</param>
    /// <param name="oldEmail">The previous address, which the email is sent to.</param>
    /// <param name="changedAt">When the Email was changed (UTC).</param>
    /// <returns>The content.</returns>
    public static EmailContent EmailChanged(User user, string oldEmail, DateTime changedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(oldEmail);

        return ForUser(
            EmailType.EmailChanged,
            user,
            link: null,
            (EmailPlaceholders.OldEmail, oldEmail),
            (EmailPlaceholders.ChangedAt, EmailFormat.Time(changedAt))) with
        {
            ToAddress = oldEmail
        };
    }

    /// <summary>
    ///     The email with a code to sign in. It has no link, so nothing in it can be clicked by mistake.
    /// </summary>
    /// <param name="user">The User who signs in.</param>
    /// <param name="code">The code.</param>
    /// <param name="validFor">How long the code works.</param>
    /// <returns>The content.</returns>
    public static EmailContent SignInCode(User user, string code, TimeSpan validFor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        return ForUser(EmailType.SignInCode, user, link: null, (EmailPlaceholders.ValidFor, EmailFormat.Duration(validFor))) with
        {
            Code = code
        };
    }

    /// <summary>
    ///     The email with a link to confirm a self-registration and create the account.
    /// </summary>
    /// <param name="request">The registration, with the address and the Name entered.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <returns>The content.</returns>
    public static EmailContent Registration(PendingRegistration request, Uri link, TimeSpan validFor)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Create(
            EmailType.Registration,
            request.Email,
            request.FirstName,
            request.LastName,
            link,
            (EmailPlaceholders.ValidFor, EmailFormat.Duration(validFor)));
    }

    /// <summary>
    ///     The email to the address of a registration that an account with it exists already. It replaces the
    ///     confirmation link, so the registration page does not reveal which addresses have an account.
    /// </summary>
    /// <param name="user">The User who has the address.</param>
    /// <param name="signInLink">The link to the sign-in page.</param>
    /// <param name="resetLink">The link to the "Forgot password?" page, or null if it is not offered.</param>
    /// <returns>The content.</returns>
    public static EmailContent AlreadyRegistered(User user, Uri signInLink, Uri? resetLink)
    {
        EmailRenderer.EnsureHttpLink(resetLink);

        return ForUser(EmailType.AlreadyRegistered, user, signInLink, (EmailPlaceholders.PasswordResetLink, resetLink?.AbsoluteUri));
    }

    /// <summary>
    ///     The email that tells a self-registered User that an administrator approved their account.
    /// </summary>
    /// <param name="user">The approved User.</param>
    /// <param name="signInLink">The link to the sign-in page.</param>
    /// <returns>The content.</returns>
    public static EmailContent AccountApproved(User user, Uri signInLink)
        => ForUser(EmailType.AccountApproved, user, signInLink);

    private static EmailContent ForUser(EmailType type, User user, Uri? link, params (string Name, string? Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(user);

        return Create(type, user.Email, user.FirstName, user.LastName, link, values);
    }

    private static EmailContent Create(
        EmailType type,
        string toAddress,
        string firstName,
        string lastName,
        Uri? link,
        params (string Name, string? Value)[] values)
    {
        EmailRenderer.EnsureHttpLink(link);

        var all = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [EmailPlaceholders.UserFirstName] = firstName,
            [EmailPlaceholders.UserLastName] = lastName,
            [EmailPlaceholders.UserEmail] = toAddress
        };

        foreach (var (name, value) in values)
        {
            all[name] = value;
        }

        return new EmailContent(type, toAddress, firstName, lastName, all, link);
    }
}

/// <summary>
///     Formats the values of the emails, the same way on the pages that mention them.
/// </summary>
public static class EmailFormat
{
    /// <summary>
    ///     Formats a duration, e.g. <c>30 minutes</c>, <c>24 hours</c> or <c>7 days</c>.
    /// </summary>
    /// <param name="duration">The duration, at least one minute.</param>
    /// <returns>The duration in days from two whole days on, in hours if it is a multiple of an hour, otherwise in minutes.</returns>
    public static string Duration(TimeSpan duration)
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

    /// <summary>
    ///     Formats a point in time, e.g. <c>2026-11-20 14:05 UTC</c>.
    /// </summary>
    /// <param name="value">The point in time (UTC).</param>
    /// <returns>The date and time to the minute, in UTC.</returns>
    public static string Time(DateTime value)
        => value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";
}
