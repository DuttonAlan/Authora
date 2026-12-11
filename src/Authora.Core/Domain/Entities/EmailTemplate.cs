// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     The texts an administrator chose for one email in one language, instead of the built-in ones. A text left empty
///     keeps the built-in text; the layout, the link and the code are always Authora's.
/// </summary>
/// <remarks>
///     The texts are plain text with placeholders such as <c>{{user.firstName}}</c>, never HTML. Which placeholders an
///     email offers is checked by the application before the texts are set. There is at most one per email type and
///     language.
/// </remarks>
public sealed class EmailTemplate
{
    /// <summary>
    ///     The language of the neutral built-in texts, which a missing translation falls back to.
    /// </summary>
    public const string DefaultLanguage = "en";

    /// <summary>
    ///     Maximum length of a language tag (BCP 47).
    /// </summary>
    public const int LanguageMaxLength = 35;

    /// <summary>
    ///     Maximum length of the subject.
    /// </summary>
    public const int SubjectMaxLength = 200;

    /// <summary>
    ///     Maximum length of the text of the button.
    /// </summary>
    public const int ButtonTextMaxLength = 60;

    /// <summary>
    ///     Maximum length of the text before and of the text after the link or code.
    /// </summary>
    public const int ParagraphsMaxLength = 2000;

    private EmailTemplate()
    {
    }

    /// <summary>
    ///     Id of the template.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     The email the texts are for.
    /// </summary>
    public EmailType Type { get; private set; }

    /// <summary>
    ///     The language of the texts, e.g. <c>en</c>.
    /// </summary>
    public string Language { get; private set; } = DefaultLanguage;

    /// <summary>
    ///     The subject line, or null for the built-in one. A single line.
    /// </summary>
    public string? Subject { get; private set; }

    /// <summary>
    ///     The text before the link or code, with the greeting, or null for the built-in one. Paragraphs are separated
    ///     by an empty line.
    /// </summary>
    public string? Intro { get; private set; }

    /// <summary>
    ///     The text of the button that opens the link, or null for the built-in one. Only for emails with a link.
    /// </summary>
    public string? ButtonText { get; private set; }

    /// <summary>
    ///     The text after the link or code, or null for the built-in one. Paragraphs are separated by an empty line.
    /// </summary>
    public string? Outro { get; private set; }

    /// <summary>
    ///     Date and time of creation in UTC.
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    ///     Date and time of the last change in UTC.
    /// </summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>
    ///     Whether an administrator changed at least one of the texts.
    /// </summary>
    public bool IsCustomized => (Subject ?? Intro ?? ButtonText ?? Outro) is not null;

    /// <summary>
    ///     Creates a template without texts, so every text is still the built-in one.
    /// </summary>
    /// <param name="type">The email.</param>
    /// <param name="language">The language, e.g. <c>en</c>.</param>
    /// <returns>The template.</returns>
    /// <exception cref="DomainValidationException">Thrown when the email type is not defined or the language is empty or too long.</exception>
    public static EmailTemplate Create(EmailType type, string language = DefaultLanguage)
    {
        if (!Enum.IsDefined(type))
        {
            throw new DomainValidationException("The email type is not supported.", nameof(type));
        }

        DomainValidationException.ThrowIfNullOrWhiteSpace(language);

        if (language.Length > LanguageMaxLength)
        {
            throw new DomainValidationException($"Language must not be longer than {LanguageMaxLength} characters.", nameof(language));
        }

        return new EmailTemplate { Type = type, Language = language.Trim() };
    }

    /// <summary>
    ///     Normalizes a text as it is stored: line breaks become <c>\n</c>, the text is trimmed, and an empty text
    ///     becomes null.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <returns>The normalized text, or null.</returns>
    public static string? Normalize(string? text)
    {
        var normalized = text?.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();

        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    /// <summary>
    ///     Replaces all texts. Each is normalized with <see cref="Normalize"/>; a null or empty text keeps the
    ///     built-in one.
    /// </summary>
    /// <param name="subject">The subject line.</param>
    /// <param name="intro">The text before the link or code.</param>
    /// <param name="buttonText">The text of the button.</param>
    /// <param name="outro">The text after the link or code.</param>
    /// <exception cref="DomainValidationException">
    ///     Thrown when a text is too long, the subject or the button text has a line break, or a text has another
    ///     control character.
    /// </exception>
    public void SetTexts(string? subject, string? intro, string? buttonText, string? outro)
    {
        Subject = Check(subject, "Subject", SubjectMaxLength, multiline: false, nameof(subject));
        Intro = Check(intro, "Intro", ParagraphsMaxLength, multiline: true, nameof(intro));
        ButtonText = Check(buttonText, "Button text", ButtonTextMaxLength, multiline: false, nameof(buttonText));
        Outro = Check(outro, "Outro", ParagraphsMaxLength, multiline: true, nameof(outro));
    }

    /// <summary>
    ///     Whether the texts equal the given ones, after normalization.
    /// </summary>
    /// <param name="subject">The subject line.</param>
    /// <param name="intro">The text before the link or code.</param>
    /// <param name="buttonText">The text of the button.</param>
    /// <param name="outro">The text after the link or code.</param>
    /// <returns><see langword="true"/> if setting them would change nothing.</returns>
    public bool HasTexts(string? subject, string? intro, string? buttonText, string? outro)
    {
        return string.Equals(Subject, Normalize(subject), StringComparison.Ordinal)
            && string.Equals(Intro, Normalize(intro), StringComparison.Ordinal)
            && string.Equals(ButtonText, Normalize(buttonText), StringComparison.Ordinal)
            && string.Equals(Outro, Normalize(outro), StringComparison.Ordinal);
    }

    private static string? Check(string? text, string label, int maxLength, bool multiline, string paramName)
    {
        var normalized = Normalize(text);

        if (normalized is null)
        {
            return null;
        }

        if (normalized.Length > maxLength)
        {
            throw new DomainValidationException($"{label} must not be longer than {maxLength} characters.", paramName);
        }

        foreach (var character in normalized)
        {
            if (character == '\n' && !multiline)
            {
                throw new DomainValidationException($"{label} must be a single line.", paramName);
            }

            if (character != '\n' && char.IsControl(character))
            {
                throw new DomainValidationException($"{label} must not contain control characters.", paramName);
            }
        }

        return normalized;
    }
}
