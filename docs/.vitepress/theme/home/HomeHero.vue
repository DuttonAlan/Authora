<script setup lang="ts">
// The homepage's opening: what Authora is, the two ways in, the project's status, and the sign-in flow,
// over a slowly drifting aurora. The background is decoration only and stands still with reduced motion.
import { withBase } from 'vitepress'
import { VPButton } from 'vitepress/theme'
import SignInSequence from './SignInSequence.vue'
</script>

<template>
  <section class="home-hero">
    <div class="backdrop" aria-hidden="true">
      <div class="grid" />
      <div class="blob blob-1" />
      <div class="blob blob-2" />
      <div class="blob blob-3" />
      <div class="fade" />
    </div>

    <div class="home-container hero-grid">
      <div class="intro">
        <p class="badge">
          <span class="pulse" aria-hidden="true" />
          OAuth 2.1 · OpenID Connect · Self-hosted
        </p>
        <h1 class="headline">
          Sign-in for your apps,
          <span class="headline-accent">on your own server.</span>
        </h1>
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

      <div class="flow-wrap">
        <div class="flow-glow" aria-hidden="true" />
        <SignInSequence class="flow" />
      </div>
    </div>
  </section>
</template>

<style scoped>
.home-hero {
  position: relative;
  isolation: isolate;
  overflow: hidden;
  /* Reach up behind the transparent navigation bar so the aurora starts at the top of the window. */
  margin-top: calc(var(--vp-nav-height) * -1);
  padding: calc(var(--vp-nav-height) + 48px) 0 72px;
}

/* Background: a fine grid fading out from the center, and three blurred colour fields that drift. */
.backdrop {
  position: absolute;
  inset: 0;
  z-index: -1;
  pointer-events: none;
}

.grid {
  position: absolute;
  inset: 0;
  background-image:
    linear-gradient(to right, var(--authora-c-grid) 1px, transparent 1px),
    linear-gradient(to bottom, var(--authora-c-grid) 1px, transparent 1px);
  background-size: 56px 56px;
  mask-image: radial-gradient(ellipse 70% 60% at 50% 35%, #000 30%, transparent 75%);
}

.blob {
  position: absolute;
  border-radius: 50%;
  filter: blur(80px);
  opacity: var(--authora-aurora-opacity);
}

.blob-1 {
  top: -12%;
  left: -8%;
  width: 48vw;
  height: 48vw;
  max-width: 640px;
  max-height: 640px;
  background: #3e63dd;
}

.blob-2 {
  top: 6%;
  right: -10%;
  width: 42vw;
  height: 42vw;
  max-width: 560px;
  max-height: 560px;
  background: #2bb5a0;
}

.blob-3 {
  bottom: -20%;
  left: 30%;
  width: 36vw;
  height: 36vw;
  max-width: 480px;
  max-height: 480px;
  background: #8b5cf6;
}

.fade {
  position: absolute;
  inset: auto 0 0;
  height: 160px;
  background: linear-gradient(to bottom, transparent, var(--vp-c-bg));
}

@media (prefers-reduced-motion: no-preference) {
  .blob-1 {
    animation: drift-1 18s ease-in-out infinite alternate;
  }
  .blob-2 {
    animation: drift-2 22s ease-in-out infinite alternate;
  }
  .blob-3 {
    animation: drift-3 26s ease-in-out infinite alternate;
  }
}

@keyframes drift-1 {
  to {
    transform: translate(12vw, 8vh) scale(1.15);
  }
}

@keyframes drift-2 {
  to {
    transform: translate(-10vw, 12vh) scale(0.9);
  }
}

@keyframes drift-3 {
  to {
    transform: translate(-14vw, -10vh) scale(1.2);
  }
}

.hero-grid {
  display: grid;
  gap: 56px;
  align-items: center;
}

.intro {
  min-width: 0;
}

/* Entrance: the intro rises in line by line on first load. */
@media (prefers-reduced-motion: no-preference) {
  .intro > * {
    animation: rise 0.8s cubic-bezier(0.2, 0.7, 0.2, 1) both;
  }
  .intro > :nth-child(2) {
    animation-delay: 0.08s;
  }
  .intro > :nth-child(3) {
    animation-delay: 0.16s;
  }
  .intro > :nth-child(4) {
    animation-delay: 0.22s;
  }
  .intro > :nth-child(5) {
    animation-delay: 0.3s;
  }
  .intro > :nth-child(6) {
    animation-delay: 0.38s;
  }
  .flow-wrap {
    animation: rise 1s 0.25s cubic-bezier(0.2, 0.7, 0.2, 1) both;
  }
}

@keyframes rise {
  from {
    opacity: 0;
    transform: translateY(16px);
  }
}

.badge {
  display: inline-flex;
  gap: 10px;
  align-items: center;
  margin: 0 0 24px;
  padding: 6px 14px 6px 10px;
  border: 1px solid var(--authora-c-glass-border);
  border-radius: 999px;
  background: var(--authora-c-glass);
  backdrop-filter: blur(8px);
  color: var(--vp-c-text-1);
  font-size: 13px;
  font-weight: 500;
  letter-spacing: 0.02em;
  line-height: 20px;
}

.pulse {
  position: relative;
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: var(--authora-c-safe);
}

@media (prefers-reduced-motion: no-preference) {
  .pulse::after {
    content: '';
    position: absolute;
    inset: 0;
    border-radius: 50%;
    background: var(--authora-c-safe);
    animation: ping 2s cubic-bezier(0, 0, 0.2, 1) infinite;
  }
}

@keyframes ping {
  75%,
  100% {
    opacity: 0;
    transform: scale(2.6);
  }
}

.headline {
  max-width: 15ch;
  margin: 0;
  color: var(--vp-c-text-1);
  font-size: clamp(2.5rem, 1.6rem + 3.6vw, 4.5rem);
  font-weight: 800;
  letter-spacing: -0.035em;
  line-height: 1.02;
  text-wrap: balance;
}

.headline-accent {
  display: block;
  padding-bottom: 0.08em;
  background: linear-gradient(100deg, var(--authora-c-grad-1), var(--authora-c-grad-2) 45%, var(--authora-c-grad-3));
  background-size: 200% 100%;
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
}

@media (prefers-reduced-motion: no-preference) {
  .headline-accent {
    animation: shimmer 8s ease-in-out infinite alternate;
  }
}

@keyframes shimmer {
  to {
    background-position: 100% 0;
  }
}

.lead {
  max-width: 34rem;
  margin: 28px 0 0;
  color: var(--vp-c-text-1);
  font-size: 18px;
  line-height: 29px;
}

.lead-detail {
  max-width: 34rem;
  margin: 8px 0 0;
  color: var(--vp-c-text-2);
  font-size: 16px;
  line-height: 24px;
}

.actions {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  margin-top: 36px;
}

.actions :deep(.VPButton.brand) {
  box-shadow: 0 8px 32px -8px var(--authora-c-brand-glow);
  transition: box-shadow 0.25s, transform 0.25s;
}

.actions :deep(.VPButton.brand:hover) {
  box-shadow: 0 12px 40px -6px var(--authora-c-brand-glow);
  transform: translateY(-1px);
}

.status {
  margin: 24px 0 0;
  color: var(--vp-c-text-2);
  font-size: 14px;
  line-height: 22px;
}

.status strong {
  color: var(--vp-c-text-1);
  font-weight: 600;
}

.status a {
  color: var(--vp-c-brand-1);
  font-weight: 500;
  text-decoration: underline;
  text-underline-offset: 2px;
  white-space: nowrap;
}

.flow-wrap {
  position: relative;
  width: 100%;
  max-width: 520px;
  min-width: 0;
}

/* A soft halo behind the card. */
.flow-glow {
  position: absolute;
  inset: 10% 0;
  z-index: -1;
  border-radius: 50%;
  background: radial-gradient(closest-side, var(--authora-c-brand-glow), transparent);
  filter: blur(40px);
}

.flow {
  width: 100%;
}

@media (min-width: 960px) {
  .home-hero {
    padding: calc(var(--vp-nav-height) + 88px) 0 112px;
  }

  .hero-grid {
    grid-template-columns: minmax(0, 1.1fr) minmax(0, 1fr);
    gap: 64px;
  }

  .flow-wrap {
    justify-self: end;
  }
}
</style>
