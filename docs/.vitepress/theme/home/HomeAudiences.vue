<script setup lang="ts">
// What Authora offers, grouped by who uses it: the developers, administrators and operators of a small project.
import { withBase } from 'vitepress'

const audiences = [
  {
    icon: 'app',
    title: 'For your applications',
    summary: 'Standard OAuth 2.1 and OpenID Connect, so the client libraries you already use work with it.',
    items: [
      'Authorization Code flow, with PKCE required by default',
      'ID Tokens, UserInfo, discovery and JWKS',
      'Rotating Refresh Tokens with reuse detection',
      'Client Credentials for machine-to-machine access',
      'Sign-out started by your app, and back-channel logout',
      'Introspection and revocation for your APIs',
    ],
    link: { text: 'Connect an application', href: '/how-to/connect-an-application' },
  },
  {
    icon: 'admin',
    title: 'For administrators',
    summary: 'A browser interface at /admin, and a REST API for everything in it.',
    items: [
      'Users, Groups and Roles with fine-grained Permissions',
      'Public and Confidential Clients with exact Redirect URIs and expiring Secrets',
      'Sign-in through Google or other OpenID Connect providers',
      'Two-step verification with authenticator apps and passkeys',
      'A consent screen for third-party apps, none for your own',
      'Tokens stay on the server, never in the browser',
    ],
    link: { text: 'Manage users and access', href: '/how-to/manage-users-and-access' },
  },
  {
    icon: 'ops',
    title: 'For operators',
    summary: 'Two container images and a PostgreSQL database. Nothing else to run.',
    items: [
      'Refuses to start with an insecure production configuration',
      'Signing keys reloaded without a restart, for rotation',
      'An audit log sealed into a hash chain you can verify',
      'Health checks and documented log events',
      'Database migrations as their own image',
    ],
    link: { text: 'Deploy to production', href: '/how-to/deploy-to-production' },
  },
]
</script>

<template>
  <section class="home-section" aria-labelledby="audiences-heading">
    <div class="home-container">
      <p v-reveal class="home-eyebrow">Features</p>
      <h2 id="audiences-heading" v-reveal class="home-heading">What Authora <span class="home-gradient">does</span></h2>
      <p class="home-subheading">
        One server covers the whole sign-in of a small project, from the app that asks for a token to the person
        who keeps it running.
      </p>

      <div class="audiences">
        <article
          v-for="(audience, index) in audiences"
          :key="audience.title"
          v-reveal="index"
          v-spotlight
          class="audience home-card"
        >
          <span class="icon" aria-hidden="true">
            <svg v-if="audience.icon === 'app'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m8 9-3 3 3 3" /><path d="m16 9 3 3-3 3" /><path d="m13.5 6-3 12" /></svg>
            <svg v-else-if="audience.icon === 'admin'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="9" cy="8" r="3.5" /><path d="M2.5 20a6.5 6.5 0 0 1 13 0" /><path d="M16 4.5a3.5 3.5 0 0 1 0 7" /><path d="M18.5 14a6.5 6.5 0 0 1 3 6" /></svg>
            <svg v-else viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="7" rx="2" /><rect x="3" y="13" width="18" height="7" rx="2" /><path d="M7 7.5h.01" /><path d="M7 16.5h.01" /></svg>
          </span>
          <h3>{{ audience.title }}</h3>
          <p class="summary">{{ audience.summary }}</p>
          <ul role="list">
            <li v-for="item in audience.items" :key="item">{{ item }}</li>
          </ul>
          <a class="home-link" :href="withBase(audience.link.href)">{{ audience.link.text }}</a>
        </article>
      </div>
    </div>
  </section>
</template>

<style scoped>
.audiences {
  display: grid;
  gap: 20px;
  margin-top: 40px;
}

.audience {
  display: flex;
  flex-direction: column;
  gap: 12px;
  min-width: 0;
  padding: 28px;
}

.icon {
  display: grid;
  place-items: center;
  width: 44px;
  height: 44px;
  margin-bottom: 8px;
  border-radius: 12px;
  background: linear-gradient(135deg, var(--authora-c-grad-1), var(--authora-c-grad-3));
  box-shadow: 0 8px 24px -8px var(--authora-c-brand-glow);
  color: #fff;
}

.icon svg {
  width: 22px;
  height: 22px;
}

h3 {
  margin: 0;
  color: var(--vp-c-text-1);
  font-size: 20px;
  font-weight: 600;
  letter-spacing: -0.01em;
  line-height: 28px;
}

.summary {
  margin: 0;
  color: var(--vp-c-text-2);
  font-size: 16px;
  line-height: 24px;
}

ul {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin: 4px 0 8px;
  padding: 0;
  list-style: none;
}

li {
  position: relative;
  padding-left: 20px;
  color: var(--vp-c-text-1);
  font-size: 15px;
  line-height: 22px;
}

li::before {
  content: '';
  position: absolute;
  top: 9px;
  left: 2px;
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background-color: var(--vp-c-brand-1);
}

.home-link {
  margin-top: auto;
}

@media (min-width: 768px) {
  .audiences {
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 20px;
  }
}
</style>
