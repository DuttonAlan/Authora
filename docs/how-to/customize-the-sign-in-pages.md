# Customize the sign-in pages

Users see Authora's pages when they sign in, confirm a second factor, allow an application access, sign out and manage their account. This guide shows how to give these pages your product name, logo, colors and layout, and how each application appears on them. There is one appearance for the whole server.

You need the Permission `branding.update` (to look only: `branding.read`), and `clients.update` for the applications. The `admin` Role has all of them.

## 1. Open the settings

In the admin interface, open **Settings › Appearance**. The preview on the right shows the sign-in page as Users will see it and follows every change before you save.

## 2. Choose name, colors and layout

| Setting | What it changes |
|---|---|
| Organization or product name | Replaces "Authora" at the top of every page and in the browser tab, e.g. the name of your company, at most 60 characters. "Powered by Authora" stays at the bottom of every page. |
| Accent color | Buttons, links and focus rings. |
| Greys | The tone of backgrounds, lines and secondary text: warm, neutral or cool. |
| Corners | Sharp, rounded or round. |
| Light or dark | Follow the system of each User, or always light or always dark. |
| Layout | For the sign-in, consent and sign-out pages: a centered column; a card on the background image; or split, with the background image (or the accent color and the product name) on the left half. On narrow screens, split shows the column only. The account pages keep their own layout. |
| Design | For the admin interface and all of these pages: **Default**, with soft cards in the greys and corners above, or **Box**, a technical look with square boxes drawn with thin lines and corner marks on warm paper and numbered labels in a monospace font. Box uses its own greys and square corners, so Greys and Corners do not apply to it; the accent color, light or dark and the layout do. |
| Background | Behind the content of the admin interface and of all these pages, in either design: plain, or a faint grid of squares like drafting paper. In the card layout a background image covers it. |

The accent color must stay readable: white text on it needs a contrast of at least 4.5:1 (WCAG 2, AA). If you pick a lighter color, the page says so and offers a darker shade of it with one click; the API rejects the lighter color. Authora derives the other shades itself, e.g. the lighter accent for the dark appearance and the color of a hovered button.

Under **Application on the sign-in page**, choose whether the sign-in and two-step verification pages name the application a User comes from, see [step 4](#_4-present-your-applications). Turn it off if all your applications look the same to your Users, e.g. a company portal. The consent screen names the application anyway, because the User decides there whom to give access.
Under **Links at the bottom of every page**, add your privacy policy, terms of use and where Users get help. They must be HTTPS links; help may also be a `mailto:` address. Empty fields are not shown.

Select **Save**. The pages of this instance show the change at once. With several instances, the others load it within 30 seconds.

The admin interface takes over the accent color and the greys, so it looks like the account pages. It keeps its own corners and always follows the system's light or dark appearance.

## 3. Add a logo and a background image

Under **Logo**, upload a PNG, JPEG or WebP image of at most 256 KiB. It is shown next to the product name and as the icon of the browser tab. A wide logo about 28 pixels tall, with a transparent background, works best; give it twice that size for sharp screens.

Under **Background image**, upload one of at most 1 MiB for the card and split layouts. A calm photo or pattern about 1600 pixels wide works best; the card and its text stay on a plain surface, so the image does not need to be dark or light.

SVG is not accepted, because an SVG file can contain scripts. Authora serves the images itself, at `/branding/logo` and `/branding/background`, because the pages may not load images from other sites.

## 4. Present your applications

When a User comes from an application, the sign-in and two-step verification pages say which one: a tile with its logo, "Continue to Notes App" and the address they return to. Without a logo, the tile shows the first letter of the name in the accent color. The consent screen names it too. Turn the tile off under **Application on the sign-in page** (step 2).

To make this recognizable, open the Client in the admin interface (**Applications › Clients**) and use the panel **Sign-in page**:

- **Logo**: PNG, JPEG or WebP, at most 256 KiB, ideally square. It is shown next to the name.
- **Homepage**: the name links to it.
- **Privacy policy** and **Terms of service**: linked below the name, and on the consent screen before the User decides.

All links must be HTTPS. They follow the Client metadata of RFC 7591 (`client_uri`, `logo_uri`, `policy_uri`, `tos_uri`), except that Authora stores and serves the logo itself.

The pages only show what you configured: the Name, logo and links of an enabled Client and the origin of the Redirect URI the request uses, if it is registered for the Client. A link with an unknown Client or an unregistered Redirect URI shows no application, so nobody can make the page name another one.

## 5. Choose the languages

The pages come in English and German. Each page takes the first offered language of: the `ui_locales` an application sends with its authorization or logout request, the language the User chose on their account page (**Account › Language**), the browser's language, and the default language. To offer only some languages or change the default, set `Authora:Localization:Languages` and `Authora:Localization:DefaultLanguage` (see [Configuration](../reference/configuration.md#languages)), e.g. in the environment:

```sh
Authora__Localization__Languages__0=de
Authora__Localization__Languages__1=en
Authora__Localization__DefaultLanguage=de
```

The product name, the footer links and the Names of applications and Scopes are shown as you entered them, in every language. The emails follow the same languages; their texts are changed per language, see [Customize the emails](customize-the-emails.md#languages).

## 6. Check the result

Select **Open sign-in page** on the Appearance page. To see an application, start a sign-in from it. To see another language, change the language of your browser, or add `?ui_locales=de` to the address of the end-session page `/oauth/logout`.

## Through the admin API

The same settings are available through the [admin API](../reference/admin-api.md#branding):

```sh
curl -X PUT https://auth.example.com/api/branding \
  -H "Authorization: Bearer $ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"productName": "Acme Login", "accentColor": "#1d4ed8", "neutralTone": "Cool", "cornerStyle": "Rounded", "colorScheme": "System", "layout": "Split", "privacyUrl": "https://acme.example/privacy", "supportUrl": "mailto:help@acme.example"}'

curl -X PUT https://auth.example.com/api/branding/logo \
  -H "Authorization: Bearer $ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d "{\"image\": \"$(base64 -w0 logo.png)\"}"

curl -X PUT https://auth.example.com/api/clients/$CLIENT_ID/presentation \
  -H "Authorization: Bearer $ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"clientUri": "https://notes.example.com", "policyUri": "https://notes.example.com/privacy", "tosUri": "https://notes.example.com/terms"}'
```

`/api/branding/background` and `/api/clients/{id}/logo` take an image like the logo above.

Every change is recorded in the audit log: `branding.updated`, `branding.logo-changed`, `branding.logo-removed`, `branding.background-changed`, `branding.background-removed`, and `client.updated` for the links and logo of an application, see [Audit events](../reference/audit-events.md).

The emails Authora sends show the logo or product name and the accent color too; to change their texts, see [Customize the emails](customize-the-emails.md).
