// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Email;

/// <summary>
///     What goes into one email: the recipient, its language, the values of its placeholders and the link or code.
///     Turned into an <see cref="EmailMessage"/> by the <see cref="EmailComposer"/>. Create it with
///     <see cref="EmailContents"/>.
/// </summary>
/// <param name="Type">The email.</param>
/// <param name="ToAddress">The address of the recipient.</param>
/// <param name="FirstName">The first name of the recipient.</param>
/// <param name="LastName">The last name of the recipient.</param>
/// <param name="Values">
///     The values of the placeholders of this email, without <see cref="EmailPlaceholders.ProductName"/> and
///     <see cref="EmailPlaceholders.Issuer"/>, which the composer adds: text, or a <see cref="TimeSpan"/> or a
///     <see cref="DateTime"/> (UTC), which are formatted in the language of the email, see <see cref="EmailFormat"/>.
///     Null for an empty optional placeholder.
/// </param>
/// <param name="Link">The link of the button, for an email with <see cref="EmailAction.Link"/>.</param>
/// <param name="Code">The code, for an email with <see cref="EmailAction.Code"/>.</param>
/// <param name="Language">The language the recipient chose, e.g. <c>de</c>, or null for the default language.</param>
public sealed record EmailContent(
    EmailType Type,
    string ToAddress,
    string FirstName,
    string LastName,
    IReadOnlyDictionary<string, object?> Values,
    Uri? Link = null,
    string? Code = null,
    string? Language = null);

/// <summary>
///     Builds the <see cref="EmailContent"/> of each email Authora sends. An email to a User is written in their
///     <see cref="User.Locale"/>.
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
        => ForUser(EmailType.PasswordReset, user, link, (EmailPlaceholders.ValidFor, validFor));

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
            (EmailPlaceholders.ValidFor, validFor));

    /// <summary>
    ///     The email with a link to confirm the User's address.
    /// </summary>
    /// <param name="user">The User whose address is confirmed, with that address.</param>
    /// <param name="link">The link that contains the one-time token.</param>
    /// <param name="validFor">How long the link works.</param>
    /// <returns>The content.</returns>
    public static EmailContent EmailVerification(User user, Uri link, TimeSpan validFor)
        => ForUser(EmailType.EmailVerification, user, link, (EmailPlaceholders.ValidFor, validFor));

    /// <summary>
    ///     The email that tells a User that their password was changed, so they notice if someone else did it.
    /// </summary>
    /// <param name="user">The User whose password was changed.</param>
    /// <param name="changedAt">When the password was changed (UTC).</param>
    /// <returns>The content.</returns>
    public static EmailContent PasswordChanged(User user, DateTime changedAt)
        => ForUser(EmailType.PasswordChanged, user, link: null, (EmailPlaceholders.ChangedAt, changedAt));

    /// <summary>
    ///     The email that tells a User that their password was reset with a link, so they notice if someone else did it.
    /// </summary>
    /// <param name="user">The User whose password was reset.</param>
    /// <param name="resetAt">When the password was reset (UTC).</param>
    /// <returns>The content.</returns>
    public static EmailContent PasswordWasReset(User user, DateTime resetAt)
        => ForUser(EmailType.PasswordWasReset, user, link: null, (EmailPlaceholders.ResetAt, resetAt));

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
            (EmailPlaceholders.ChangedAt, changedAt)) with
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

        return ForUser(EmailType.SignInCode, user, link: null, (EmailPlaceholders.ValidFor, validFor)) with
        {
            Code = code
        };
    }

    /// <summary>
    ///     The email with a link to confirm a self-registration and create the account, in the language of the
    ///     registration page.
    /// </summary>
    /// <param name="request">The registration, with the address, the Name entered and the language.</param>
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
            request.Locale,
            link,
            (EmailPlaceholders.ValidFor, validFor));
    }

    /// <summary>
    ///     The email to the address of a registration that an account with it exists already. It replaces the
    ///     confirmation link, so the registration page does not reveal which addresses have an account.
    /// </summary>
    /// <param name="user">The User who has the address.</param>
    /// <param name="signInLink">The link to the sign-in page.</param>
    /// <param name="resetLink">The link to the "Forgot password?" page, or null if it is not offered.</param>
    /// <param name="pageLanguage">The language of the registration page, used if the User chose none.</param>
    /// <returns>The content.</returns>
    public static EmailContent AlreadyRegistered(User user, Uri signInLink, Uri? resetLink, string? pageLanguage = null)
    {
        EmailRenderer.EnsureHttpLink(resetLink);

        var content = ForUser(EmailType.AlreadyRegistered, user, signInLink, (EmailPlaceholders.PasswordResetLink, resetLink?.AbsoluteUri));

        return content with { Language = content.Language ?? pageLanguage };
    }

    /// <summary>
    ///     The email that tells a self-registered User that an administrator approved their account.
    /// </summary>
    /// <param name="user">The approved User.</param>
    /// <param name="signInLink">The link to the sign-in page.</param>
    /// <returns>The content.</returns>
    public static EmailContent AccountApproved(User user, Uri signInLink)
        => ForUser(EmailType.AccountApproved, user, signInLink);

    private static EmailContent ForUser(EmailType type, User user, Uri? link, params (string Name, object? Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(user);

        return Create(type, user.Email, user.FirstName, user.LastName, user.Locale, link, values);
    }

    private static EmailContent Create(
        EmailType type,
        string toAddress,
        string firstName,
        string lastName,
        string? language,
        Uri? link,
        params (string Name, object? Value)[] values)
    {
        EmailRenderer.EnsureHttpLink(link);

        var all = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [EmailPlaceholders.UserFirstName] = firstName,
            [EmailPlaceholders.UserLastName] = lastName,
            [EmailPlaceholders.UserEmail] = toAddress
        };

        foreach (var (name, value) in values)
        {
            all[name] = value;
        }

        return new EmailContent(type, toAddress, firstName, lastName, all, link, Language: language);
    }
}

/// <summary>
///     Formats the values of the emails, the same way on the pages that mention them.
/// </summary>
public static class EmailFormat
{
    /// <summary>
    ///     Formats a duration in the neutral language, e.g. <c>30 minutes</c>, <c>24 hours</c> or <c>7 days</c>.
    /// </summary>
    /// <param name="duration">The duration, at least one minute.</param>
    /// <returns>The duration in days from two whole days on, in hours if it is a multiple of an hour, otherwise in minutes.</returns>
    public static string Duration(TimeSpan duration) => Duration(duration, EmailTemplate.DefaultLanguage);

    /// <summary>
    ///     Formats a duration in a language, e.g. <c>30 Minuten</c> in German.
    /// </summary>
    /// <param name="duration">The duration, at least one minute.</param>
    /// <param name="language">The language, e.g. <c>de</c>.</param>
    /// <returns>The duration in days from two whole days on, in hours if it is a multiple of an hour, otherwise in minutes.</returns>
    public static string Duration(TimeSpan duration, string language)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.FromMinutes(1));

        var culture = EmailResources.Culture(language);

        if (duration.Ticks % TimeSpan.TicksPerDay == 0 && duration.Days > 1)
        {
            return string.Format(culture, EmailResources.Get("Duration.Days", language), duration.Days);
        }

        if (duration.Ticks % TimeSpan.TicksPerHour == 0)
        {
            var hours = (long)duration.TotalHours;

            return string.Format(culture, EmailResources.Get(hours == 1 ? "Duration.Hour" : "Duration.Hours", language), hours);
        }

        var minutes = (long)duration.TotalMinutes;

        return string.Format(culture, EmailResources.Get(minutes == 1 ? "Duration.Minute" : "Duration.Minutes", language), minutes);
    }

    /// <summary>
    ///     Formats a point in time in the neutral language, e.g. <c>2026-11-20 14:05 UTC</c>.
    /// </summary>
    /// <param name="value">The point in time (UTC).</param>
    /// <returns>The date and time to the minute, in UTC.</returns>
    public static string Time(DateTime value) => Time(value, EmailTemplate.DefaultLanguage);

    /// <summary>
    ///     Formats a point in time in a language, e.g. <c>20.11.2026, 14:05 UTC</c> in German.
    /// </summary>
    /// <param name="value">The point in time (UTC).</param>
    /// <param name="language">The language, e.g. <c>de</c>.</param>
    /// <returns>The date and time to the minute, in UTC.</returns>
    public static string Time(DateTime value, string language)
        => value.ToString(EmailResources.Get("Time.Format", language), EmailResources.Culture(language));

    /// <summary>
    ///     Formats the value of a placeholder, see <see cref="EmailContent.Values"/>.
    /// </summary>
    /// <param name="value">Text, a <see cref="TimeSpan"/> or a <see cref="DateTime"/>, or null.</param>
    /// <param name="language">The language, e.g. <c>de</c>.</param>
    /// <returns>The text, or null for null.</returns>
    public static string? Value(object? value, string language) => value switch
    {
        null => null,
        string text => text,
        TimeSpan duration => Duration(duration, language),
        DateTime time => Time(time, language),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };
}
