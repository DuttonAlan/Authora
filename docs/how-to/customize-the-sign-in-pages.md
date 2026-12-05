# Customize the sign-in pages

Users see Authora's pages when they sign in, confirm a second factor, allow an application access, sign out and manage their account. This guide shows how to give these pages your product name, logo and colors. There is one appearance for the whole server.

You need the Permission `branding.update` (to look only: `branding.read`). The `admin` Role has both.

## 1. Open the settings

In the admin interface, open **Settings › Appearance**. The preview on the right shows the sign-in page as Users will see it and follows every change before you save.

## 2. Choose name and colors

| Setting | What it changes |
|---|---|
| Product name | Shown at the top of every page and in the browser tab instead of "Authora", at most 60 characters. |
| Accent color | Buttons, links and focus rings. |
| Greys | The tone of backgrounds, lines and secondary text: warm, neutral or cool. |
| Corners | Sharp, rounded or round. |
| Light or dark | Follow the system of each User, or always light or always dark. |

The accent color must stay readable: white text on it needs a contrast of at least 4.5:1 (WCAG 2, AA). If you pick a lighter color, the page says so and offers a darker shade of it with one click; the API rejects the lighter color. Authora derives the other shades itself, e.g. the lighter accent for the dark appearance and the color of a hovered button.

Select **Save**. The pages of this instance show the change at once. With several instances, the others load it within 30 seconds.

The admin interface takes over the accent color only. It keeps its own greys and always follows the system's light or dark appearance.

## 3. Add a logo

Under **Logo**, upload a PNG, JPEG or WebP image of at most 256 KiB. It is shown next to the product name and as the icon of the browser tab. A wide logo about 28 pixels tall, with a transparent background, works best; give it twice that size for sharp screens.

SVG is not accepted, because an SVG file can contain scripts. Authora serves the logo itself, at `/branding/logo`, because the pages may not load images from other sites.

## 4. Check the result

Select **Open sign-in page**. When a User comes from an application, the sign-in and two-step verification pages also say which one, e.g. "Continue to Notes App", with the address they return to. This comes from the Client: its Name as you set it, and the origin of the Redirect URI the request uses, if it is registered for the Client. A link with an unknown Client or an unregistered Redirect URI shows no application, so nobody can make the page name another one.

## Through the admin API

The same settings are available through the [admin API](../reference/admin-api.md#branding):

```sh
curl -X PUT https://auth.example.com/api/branding \
  -H "Authorization: Bearer $ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"productName": "Acme Login", "accentColor": "#1d4ed8", "neutralTone": "Cool", "cornerStyle": "Rounded", "colorScheme": "System"}'

curl -X PUT https://auth.example.com/api/branding/logo \
  -H "Authorization: Bearer $ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d "{\"image\": \"$(base64 -w0 logo.png)\"}"
```

Every change is recorded in the audit log as `branding.updated`, `branding.logo-changed` or `branding.logo-removed`, see [Audit events](../reference/audit-events.md).
