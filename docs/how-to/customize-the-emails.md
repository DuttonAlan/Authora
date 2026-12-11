# Customize the emails

Authora sends emails to your Users: links to reset a password or confirm an address, invitations, sign-in codes and notices about changes to their account. This guide shows how to change their wording, so they match your product and tone. The layout stays Authora's and follows the [appearance](customize-the-sign-in-pages.md): the logo, or the product name without one, at the top, and the accent color on the button.

You need the Permission `email-templates.update` (to look only: `email-templates.read`). The `admin` Role has both. Emails are only sent with email delivery configured, see [Configuration](../reference/configuration.md#email).

## 1. Choose an email

In the admin interface, open **Settings › Emails**. The list shows every email Authora sends, when it is sent, and in which languages its texts were changed.

| Email | When it is sent |
|---|---|
| Password reset | A User asked for a link with "Forgot password?", or an administrator sent one. |
| Invitation | A new User was created without a password and chooses it. |
| Invitation without password | A setup link when passwords are off, or the account was used before. |
| Email verification | A link to confirm an email address. |
| Password changed | A User changed or added their password. |
| Password was reset | A User chose a new password with a reset link. |
| Email changed | To the previous address, after the address of an account was changed. |
| Sign-in code | A code to sign in, instead of the password or after it. |
| Registration | A link to confirm a self-registration and create the account. |
| Already registered | Instead of the registration link, when the address has an account already. |
| Account approved | An administrator approved a self-registered account. |

<!-- Placeholders are written like Vue interpolations, so this part is not compiled. -->
::: v-pre

## 2. Change the texts

Each email has four texts: the **subject**, the text **before the link** (with the greeting), the **button** and the text **after the link**. Emails with a code have no button; the notices have neither a link nor a code. The link, the code and the layout are always inserted by Authora and cannot be removed.

The texts are plain text. Separate paragraphs with an empty line; a single line break stays a line break. HTML is shown as typed, so a text cannot change the layout or add links. A field you leave empty uses the built-in text, shown greyed out.

Placeholders insert the values of each email. Select one in the **Placeholders** panel to insert it at the cursor:

| Placeholder | Value | Emails |
|---|---|---|
| `{{user.firstName}}`, `{{user.lastName}}` | The name of the recipient. | All |
| `{{user.email}}` | The email address of the account. For *Email changed*, the new address. | All |
| `{{productName}}` | The product name of the appearance. | All |
| `{{issuer}}` | The address of Authora, e.g. `https://auth.example.com`. | All |
| `{{validFor}}` | How long the link or code works, e.g. `30 minutes`. | Links and codes, except *Already registered* and *Account approved* |
| `{{changedAt}}` | When the password or address was changed, e.g. `2026-11-20 14:05 UTC`. | *Password changed*, *Email changed* |
| `{{resetAt}}` | When the password was reset. | *Password was reset* |
| `{{oldEmail}}` | The previous address, which the email goes to. | *Email changed* |
| `{{passwordResetLink}}` | The link to the "Forgot password?" page. | *Already registered* |

Other placeholders are rejected when you save. `{{passwordResetLink}}` is empty while passwords are off; a paragraph that contains it is then left out, so write it in a paragraph of its own.

The preview on the right shows the email with sample values and follows every change. Select **Save**: the next email uses the new texts, on every instance. Saving is recorded in the audit log as `email-template.updated`, with the texts.

## 3. Send a test email

Select **Send test email** to receive the email with the texts in the editor, saved or not, at your own address. It uses your name and sample values; the subject starts with `[Test]`, the link opens the sign-in page and the code is `123456`, so nothing in it works as a real link or code.

## 4. Go back to the built-in texts

Select **Reset to default** on the page of an email. Your texts are removed, and the email uses the built-in texts again, including improvements in later versions of Authora. This is recorded as `email-template.reset`.

## Languages

Authora writes each email in the language of its recipient: the language the User chose on their account page, for a registration the language of the registration page (the new account keeps it), otherwise the default language `Authora:Localization:DefaultLanguage` (see [Configuration](../reference/configuration.md#languages)). It does not matter in which language the page was shown that caused the email.

The texts are changed per language: choose the language at the top of an email's page. A language whose texts you did not change uses, for the whole email, the changed texts of the default language if there are any, otherwise the built-in texts in its own language. So an email never mixes languages; to keep German emails German after changing the English ones, change the German ones too. `{{validFor}}`, `{{changedAt}}` and `{{resetAt}}` are written in the language of the texts, e.g. `30 Minuten` and `20.11.2026, 14:05 UTC` in German.

## Through the admin API

The same is available through the [admin API](../reference/admin-api.md#email-templates):

```sh
curl "https://auth.example.com/api/email-templates/password-reset?language=de" \
  -H "Authorization: Bearer $ACCESS_TOKEN"

curl -X PUT https://auth.example.com/api/email-templates/password-reset \
  -H "Authorization: Bearer $ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"subject": "Reset your {{productName}} password", "intro": "Hi {{user.firstName}},\n\nopen this link within {{validFor}} to choose a new password:", "buttonText": "Choose a new password", "outro": null}'

curl -X POST https://auth.example.com/api/email-templates/password-reset/test \
  -H "Authorization: Bearer $ACCESS_TOKEN"

curl -X DELETE https://auth.example.com/api/email-templates/password-reset \
  -H "Authorization: Bearer $ACCESS_TOKEN"
```

`"outro": null` keeps the built-in text after the link. Every endpoint takes `?language=`, e.g. `de`, for the texts of that language; without it, the default language.

:::
