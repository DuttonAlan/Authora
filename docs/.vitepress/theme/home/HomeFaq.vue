<script setup lang="ts">
// Short answers to the questions people ask before trying Authora. Native <details>, so no script is needed.
// Keep the answers in sync with the pages they link to.
import { withBase } from 'vitepress'

const questions = [
  {
    q: 'What is Authora?',
    a: 'An OAuth 2.1 authorization server and OpenID Connect provider that you run yourself. Your applications send people to Authora to sign in and get back standard tokens.',
    link: { text: 'Architecture', href: '/explanation/architecture' },
  },
  {
    q: 'Who is it for?',
    a: 'Small projects that want one place for sign-in across their applications, without a hosted service and without building authentication into every app.',
  },
  {
    q: 'What do I need to run it?',
    a: 'One container and one PostgreSQL database. Migrations ship as their own image, and an RSA key signs the ID Tokens.',
    link: { text: 'Deploy to production', href: '/how-to/deploy-to-production' },
  },
  {
    q: 'Does it work with my framework?',
    a: 'Authora speaks standard OAuth 2.1 and OpenID Connect, so any client library that supports the Authorization Code flow with PKCE can connect to it.',
    link: { text: 'Connect an application', href: '/how-to/connect-an-application' },
  },
  {
    q: 'Is it free?',
    a: 'Yes. Authora is open source under the MIT License.',
  },
  {
    q: 'Is it ready for production?',
    a: 'Authora is an early project and has not had an independent security audit. It passes the OpenID Foundation conformance tests it runs, but that is not a certification. Weigh that before you protect production data with it.',
    link: { text: 'Security model', href: '/explanation/security-model' },
  },
  {
    q: 'What is not supported?',
    a: 'Among others: self-registration with a password, passwordless sign-in with a passkey, front-channel logout and dynamic Client registration.',
    link: { text: 'Standards and limitations', href: '/reference/standards#not-supported' },
  },
]
</script>

<template>
  <section class="home-section" aria-labelledby="faq-heading">
    <div class="home-container faq-grid">
      <h2 id="faq-heading" class="home-heading">Questions</h2>
      <div class="faq">
        <details v-for="item in questions" :key="item.q">
          <summary>{{ item.q }}</summary>
          <p>
            {{ item.a }}
            <a v-if="item.link" class="home-link" :href="withBase(item.link.href)">{{ item.link.text }}</a>
          </p>
        </details>
      </div>
    </div>
  </section>
</template>

<style scoped>
.faq-grid {
  display: grid;
  gap: var(--home-block);
}

.faq {
  min-width: 0;
  border-top: 1px solid var(--vp-c-divider);
}

details {
  border-bottom: 1px solid var(--vp-c-divider);
}

summary {
  display: flex;
  justify-content: space-between;
  gap: 16px;
  padding: 20px 0;
  color: var(--vp-c-text-1);
  font-size: 17px;
  font-weight: 500;
  line-height: 26px;
  cursor: pointer;
  list-style: none;
}

summary::-webkit-details-marker {
  display: none;
}

summary::after {
  content: '+';
  flex: none;
  color: var(--vp-c-text-2);
  font-size: 22px;
  font-weight: 300;
}

details[open] summary::after {
  content: '−';
}

summary:focus-visible {
  outline: 2px solid var(--vp-c-text-1);
  outline-offset: 2px;
}

p {
  max-width: 40rem;
  margin: 0;
  padding: 0 0 24px;
  color: var(--vp-c-text-2);
  font-size: 15px;
  line-height: 24px;
}

.home-link {
  display: inline;
  margin-left: 4px;
  font-size: 15px;
}

@media (min-width: 960px) {
  .faq-grid {
    grid-template-columns: minmax(0, 0.8fr) minmax(0, 1.2fr);
    column-gap: var(--home-column);
  }
}
</style>
