<script setup lang="ts">
// The homepage's opening: what Authora is, the two ways in, and the project's status.
import { withBase } from 'vitepress'
import { VPButton } from 'vitepress/theme'
</script>

<template>
  <section class="home-hero">
    <div class="home-container intro">
      <p class="protocols">OAuth 2.1 · OpenID Connect · Self-hosted</p>
      <h1 class="headline">Sign-in for your apps, on your own server.</h1>
      <p class="lead">
        Authora is a lightweight identity server for small projects. Your applications send people to Authora to
        sign in and get back standard tokens, so none of them has to build its own authentication.
      </p>
      <p class="lead-detail">One container and one PostgreSQL database. Built on .NET, MIT licensed.</p>

      <div class="actions">
        <VPButton tag="a" size="big" theme="brand" text="Get started →" :href="withBase('/tutorials/getting-started')" />
        <VPButton tag="a" size="big" theme="alt" text="View on GitHub" href="https://github.com/DuttonAlan/Authora" />
      </div>

      <p class="status">
        <strong>Early project.</strong> No independent security audit yet.
        <a :href="withBase('/explanation/security-model')">Read the security model</a>
      </p>
    </div>
  </section>
</template>

<style scoped>
.home-hero {
  padding: var(--home-section) 0;
}

.protocols {
  margin: 0 0 16px;
  color: var(--vp-c-text-2);
  font-family: var(--vp-font-family-mono);
  font-size: 12px;
  line-height: 20px;
}

.headline {
  max-width: 16ch;
  margin: 0;
  color: var(--vp-c-text-1);
  font-size: clamp(2.5rem, 1.5rem + 4vw, 5rem);
  font-weight: 500;
  letter-spacing: -0.035em;
  line-height: 1.05;
  text-wrap: balance;
}

.lead,
.lead-detail {
  max-width: 36rem;
  font-size: 20px;
  line-height: 30px;
}

.lead {
  margin: 32px 0 0;
  color: var(--vp-c-text-1);
}

.lead-detail {
  margin: 8px 0 0;
  color: var(--vp-c-text-2);
}

.actions {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  margin-top: 40px;
}

.status {
  margin: 32px 0 0;
  color: var(--vp-c-text-2);
  font-size: 14px;
  line-height: 22px;
}

.status strong {
  color: var(--vp-c-text-1);
  font-weight: 600;
}

.status a {
  color: var(--vp-c-text-1);
  font-weight: 500;
  text-decoration: underline;
  text-underline-offset: 2px;
  white-space: nowrap;
}

@media (min-width: 960px) {
  .home-hero {
    padding-top: 128px;
  }
}
</style>
