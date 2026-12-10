// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Text;

using Authora.Core.Application.Appearance;
using Authora.Core.Application.Appearance.Get;

namespace Authora.Core.Application.Email;

/// <summary>
///     The parts of the Branding an email shows: the product name or the logo at the top, and the accent color of its
///     button.
/// </summary>
/// <param name="ProductName">The product name.</param>
/// <param name="AccentColor">The accent color as <c>#rrggbb</c>.</param>
/// <param name="LogoUrl">The absolute address of the logo, or null to show the product name.</param>
/// <param name="Issuer">The address of Authora, for the placeholder <c>{{issuer}}</c>.</param>
public sealed record EmailBranding(string ProductName, string AccentColor, string? LogoUrl, string Issuer)
{
    /// <summary>
    ///     Takes the parts of a Branding.
    /// </summary>
    /// <param name="branding">The Branding.</param>
    /// <param name="issuer">The Issuer, which the logo is served from.</param>
    /// <returns>The parts for the emails.</returns>
    public static EmailBranding From(BrandingSnapshot branding, string issuer)
    {
        ArgumentNullException.ThrowIfNull(branding);

        // Mail clients load images from the internet, so the address of the logo is absolute.
        var logoUrl = branding.HasLogo ? $"{issuer}{GetBrandingService.LogoPath}?v={branding.Version}" : null;

        return new EmailBranding(branding.ProductName, branding.AccentColor.ToString(), logoUrl, issuer);
    }
}

/// <summary>
///     Lays out the emails: the texts with their placeholders filled, and the link or code between them, as plain text
///     and as HTML with the same content.
/// </summary>
/// <remarks>
///     The texts are plain text: everything in the HTML version, texts and values alike, is HTML encoded, so neither a
///     template nor a name like <c>&lt;b&gt;</c> can add markup. The layout is fixed and follows the Branding.
/// </remarks>
public static class EmailRenderer
{
    private const string Font = "-apple-system,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";

    /// <summary>
    ///     Renders an email.
    /// </summary>
    /// <param name="definition">The email.</param>
    /// <param name="texts">The texts that apply, built-in or chosen by an administrator.</param>
    /// <param name="content">The recipient, the values and the link or code.</param>
    /// <param name="branding">The product name, the logo and the accent color.</param>
    /// <param name="language">The language of the texts, e.g. <c>en</c>.</param>
    /// <returns>The email to send.</returns>
    /// <exception cref="ArgumentException">Thrown when the link or code the email needs is missing, or the link is not an absolute HTTP(S) URL.</exception>
    public static EmailMessage Render(EmailDefinition definition, EmailTexts texts, EmailContent content, EmailBranding branding, string language)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(branding);

        EnsureHttpLink(content.Link);

        var url = definition.Action == EmailAction.Link
            ? content.Link?.AbsoluteUri ?? throw new ArgumentException("The email needs a link.", nameof(content))
            : null;

        var code = definition.Action == EmailAction.Code
            ? content.Code ?? throw new ArgumentException("The email needs a code.", nameof(content))
            : null;

        // Durations and points in time in the language of the texts, which may be the default language when the
        // email falls back to a template in it.
        var values = content.Values.ToDictionary(
            entry => entry.Key,
            entry => EmailFormat.Value(entry.Value, language),
            StringComparer.Ordinal);

        values[EmailPlaceholders.ProductName] = branding.ProductName;
        values[EmailPlaceholders.Issuer] = branding.Issuer;

        var subject = EmailText.FillLine(texts.Subject, values);
        var intro = EmailText.FillParagraphs(texts.Intro, values);
        var outro = EmailText.FillParagraphs(texts.Outro, values);
        var buttonText = texts.ButtonText is null ? null : EmailText.FillLine(texts.ButtonText, values);

        var text = new StringBuilder();
        AppendText(text, EmailText.JoinAsText(intro));
        AppendText(text, url ?? code);
        AppendText(text, EmailText.JoinAsText(outro));
        text.Append("\r\n");

        var html = new StringBuilder()
            .Append("<!DOCTYPE html>\r\n")
            .Append("<html lang=\"").Append(Encode(language)).Append("\">\r\n<head>\r\n<meta charset=\"utf-8\">\r\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\r\n")
            .Append("<title>").Append(Encode(subject)).Append("</title>\r\n</head>\r\n")
            .Append("<body style=\"margin:0;padding:24px;background:#f5f5f7;font-family:").Append(Font).Append(";color:#1d1d1f;\">\r\n")
            .Append("<div style=\"max-width:560px;margin:0 auto;\">\r\n")
            .Append("<p style=\"margin:0 0 16px;text-align:center;font-size:18px;font-weight:600;\">");

        if (branding.LogoUrl is not null)
        {
            html.Append("<img src=\"").Append(Encode(branding.LogoUrl)).Append("\" alt=\"").Append(Encode(branding.ProductName))
                .Append("\" height=\"40\" style=\"height:40px;max-width:240px;border:0;\">");
        }
        else
        {
            html.Append(Encode(branding.ProductName));
        }

        html.Append("</p>\r\n")
            .Append("<div style=\"padding:32px;background:#ffffff;border-radius:8px;line-height:1.5;\">\r\n");

        AppendParagraphs(html, intro);

        if (url is not null)
        {
            html.Append("<p><a href=\"").Append(Encode(url))
                .Append("\" style=\"display:inline-block;padding:10px 20px;background:").Append(Encode(branding.AccentColor))
                .Append(";color:#ffffff;text-decoration:none;border-radius:6px;\">")
                .Append(Encode(string.IsNullOrWhiteSpace(buttonText) ? url : buttonText)).Append("</a></p>\r\n")
                .Append("<p style=\"font-size:13px;color:#6e6e73;word-break:break-all;\">").Append(Encode(url)).Append("</p>\r\n");
        }

        if (code is not null)
        {
            html.Append("<p style=\"font-size:28px;font-weight:600;letter-spacing:6px;font-family:ui-monospace,Menlo,Consolas,monospace;\">")
                .Append(Encode(code)).Append("</p>\r\n");
        }

        AppendParagraphs(html, outro);

        html.Append("</div>\r\n</div>\r\n</body>\r\n</html>\r\n");

        return new EmailMessage(
            content.ToAddress,
            $"{content.FirstName} {content.LastName}",
            subject,
            text.ToString(),
            html.ToString(),
            definition.Purpose);
    }

    /// <summary>
    ///     Ensures that a link is an absolute HTTP(S) URL.
    /// </summary>
    /// <param name="link">The link, or null.</param>
    /// <exception cref="ArgumentException">Thrown when the link is not an absolute HTTP(S) URL.</exception>
    public static void EnsureHttpLink(Uri? link)
    {
        if (link is not null
            && (!link.IsAbsoluteUri || (link.Scheme != Uri.UriSchemeHttps && link.Scheme != Uri.UriSchemeHttp)))
        {
            throw new ArgumentException("The link must be an absolute HTTP(S) URL.", nameof(link));
        }
    }

    private static void AppendText(StringBuilder text, string? part)
    {
        if (string.IsNullOrEmpty(part))
        {
            return;
        }

        if (text.Length > 0)
        {
            text.Append("\r\n\r\n");
        }

        text.Append(part);
    }

    private static void AppendParagraphs(StringBuilder html, IReadOnlyList<IReadOnlyList<string>> paragraphs)
    {
        foreach (var paragraph in paragraphs)
        {
            html.Append("<p>").AppendJoin("<br>\r\n", paragraph.Select(Encode)).Append("</p>\r\n");
        }
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
