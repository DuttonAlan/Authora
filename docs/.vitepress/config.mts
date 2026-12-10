import { posix } from 'node:path'
import { defineConfig } from 'vitepress'

const repository = 'https://github.com/DuttonAlan/Authora'

export default defineConfig({
  title: 'Authora',
  description:
    'A lightweight, self-hosted identity and access management server: OAuth 2.1 authorization server and OpenID Connect provider, built on .NET and PostgreSQL.',
  lang: 'en-US',
  base: '/',
  cleanUrls: true,

  // The guides link to a local Authora at https://localhost:….
  ignoreDeadLinks: 'localhostLinks',

  // docs/README.md is the index on GitHub; on the website it is the documentation overview, index.md is the homepage.
  rewrites: {
    'README.md': 'overview.md',
  },

  head: [
    ['link', { rel: 'icon', type: 'image/svg+xml', href: '/logo.svg' }],
    ['meta', { name: 'theme-color', media: '(prefers-color-scheme: light)', content: '#ffffff' }],
    ['meta', { name: 'theme-color', media: '(prefers-color-scheme: dark)', content: '#1b1b1f' }],
    ['meta', { property: 'og:type', content: 'website' }],
    ['meta', { property: 'og:site_name', content: 'Authora' }],
    ['meta', { property: 'og:title', content: 'Authora: self-hosted OAuth 2.1 and OpenID Connect' }],
    ['meta', { property: 'og:description', content: 'Sign-in for your apps, on your own server.' }],
    ['meta', { property: 'og:image', content: 'https://authora.alandutton.de/og-image.png' }],
    ['meta', { name: 'twitter:card', content: 'summary_large_image' }],
  ],

  markdown: {
    config(md) {
      // Links that leave docs/ (CHANGELOG.md, SECURITY.md, Dockerfile, …) point to the file on GitHub.
      const linkOpen = md.renderer.rules.link_open
      md.renderer.rules.link_open = (tokens, idx, options, env, self) => {
        const href = tokens[idx].attrGet('href')
        if (href?.startsWith('../')) {
          const target = posix.normalize(posix.join('docs', posix.dirname(env.relativePath), href))
          if (!target.startsWith('docs/')) {
            tokens[idx].attrSet('href', `${repository}/blob/main/${target}`)
          }
        }
        return linkOpen ? linkOpen(tokens, idx, options, env, self) : self.renderToken(tokens, idx, options)
      }

      // Mermaid diagrams are rendered in the browser by the Mermaid component (theme/Mermaid.vue).
      const fence = md.renderer.rules.fence!
      md.renderer.rules.fence = (tokens, idx, options, env, self) => {
        const token = tokens[idx]
        if (token.info.trim() === 'mermaid') {
          return `<Mermaid code="${encodeURIComponent(token.content)}" />`
        }
        return fence(tokens, idx, options, env, self)
      }
    },
  },

  themeConfig: {
    logo: '/logo.svg',

    nav: [
      { text: 'Documentation', link: '/overview', activeMatch: '^/(overview|tutorials|how-to|reference|explanation)/?' },
      { text: 'Getting started', link: '/tutorials/getting-started' },
      { text: 'Changelog', link: `${repository}/blob/main/CHANGELOG.md` },
    ],

    sidebar: [
      { text: 'Overview', link: '/overview' },
      {
        text: 'Tutorials',
        items: [
          { text: 'Getting started', link: '/tutorials/getting-started' },
          { text: 'Your first application', link: '/tutorials/first-application' },
        ],
      },
      {
        text: 'How-to: running Authora',
        items: [
          { text: 'Deploy to production', link: '/how-to/deploy-to-production' },
          { text: 'Configure a reverse proxy', link: '/how-to/configure-a-reverse-proxy' },
          { text: 'Monitor Authora', link: '/how-to/monitor-authora' },
          { text: 'Apply database migrations and upgrade', link: '/how-to/upgrade-authora' },
          { text: 'Persist Data Protection keys', link: '/how-to/persist-data-protection-keys' },
          { text: 'Rotate signing keys', link: '/how-to/rotate-signing-keys' },
          { text: 'Back up and restore', link: '/how-to/back-up-and-restore' },
          { text: 'Run Authora from source', link: '/how-to/run-from-source' },
        ],
      },
      {
        text: 'How-to: using Authora',
        items: [
          { text: 'Connect an application', link: '/how-to/connect-an-application' },
          { text: 'Protect an API with introspection', link: '/how-to/protect-an-api' },
          { text: 'Manage users and access', link: '/how-to/manage-users-and-access' },
          { text: 'Choose how Users sign in', link: '/how-to/configure-sign-in' },
          { text: 'Allow self-registration', link: '/how-to/allow-self-registration' },
          { text: 'Require multi-factor authentication', link: '/how-to/require-multi-factor-authentication' },
          { text: 'Sign in with Google', link: '/how-to/sign-in-with-google' },
          { text: 'Add an external identity provider', link: '/how-to/add-an-external-identity-provider' },
          { text: 'Call the admin API', link: '/how-to/call-the-admin-api' },
          { text: 'Customize the sign-in pages', link: '/how-to/customize-the-sign-in-pages' },
          { text: 'Customize the emails', link: '/how-to/customize-the-emails' },
        ],
      },
      {
        text: 'How-to: advanced',
        collapsed: true,
        items: [
          { text: 'Receive back-channel logout', link: '/how-to/receive-back-channel-logout' },
          { text: 'Validate JWT Access Tokens', link: '/how-to/validate-jwt-access-tokens' },
          { text: 'Use pushed authorization requests', link: '/how-to/use-pushed-authorization-requests' },
          { text: 'Bind tokens with DPoP', link: '/how-to/bind-tokens-with-dpop' },
          { text: 'Run several instances', link: '/how-to/run-several-instances' },
          { text: 'Stream audit events', link: '/how-to/stream-audit-events' },
          { text: 'Check the integrity of the audit log', link: '/how-to/verify-the-audit-log' },
          { text: 'Run the conformance tests', link: '/how-to/run-the-conformance-tests' },
        ],
      },
      {
        text: 'Reference',
        items: [
          { text: 'Configuration', link: '/reference/configuration' },
          { text: 'OAuth endpoints', link: '/reference/oauth-endpoints' },
          { text: 'OpenID Connect', link: '/reference/openid-connect' },
          { text: 'Admin API', link: '/reference/admin-api' },
          { text: 'Audit events', link: '/reference/audit-events' },
          { text: 'HTTP security headers and cookies', link: '/reference/http-security' },
          { text: 'Health checks', link: '/reference/health-checks' },
          { text: 'Log events', link: '/reference/log-events' },
          { text: 'Metrics and traces', link: '/reference/telemetry' },
          { text: 'Standards and limitations', link: '/reference/standards' },
        ],
      },
      {
        text: 'Explanation',
        items: [
          { text: 'Architecture', link: '/explanation/architecture' },
          { text: 'The access model', link: '/explanation/access-model' },
          { text: 'Tokens, Grants and Sessions', link: '/explanation/tokens-and-sessions' },
          { text: 'Security model', link: '/explanation/security-model' },
          { text: 'The admin interface', link: '/explanation/admin-interface' },
          { text: 'Audit log integrity', link: '/explanation/audit-log-integrity' },
        ],
      },
    ],

    socialLinks: [{ icon: 'github', link: repository }],

    search: { provider: 'local' },

    editLink: {
      pattern: `${repository}/edit/main/docs/:path`,
      text: 'Edit this page on GitHub',
    },

    outline: { level: [2, 3] },

    notFound: {
      title: 'Page not found',
      quote: 'This page may have moved. Try the search above, or start again from the homepage.',
      linkLabel: 'Go to the homepage',
      linkText: 'Go to the homepage',
    },

    footer: {
      message: 'Released under the MIT License.',
      copyright: 'Copyright © Alan Dutton',
    },
  },
})
