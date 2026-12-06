<script setup lang="ts">
// The homepage's closing call to action.
import { withBase } from 'vitepress'
import { VPButton } from 'vitepress/theme'
</script>

<template>
  <section class="cta-section" aria-labelledby="cta-heading">
    <div class="home-container">
      <div v-reveal class="cta">
        <div class="glow" aria-hidden="true" />
        <img class="logo" :src="withBase('/logo.svg')" alt="" width="56" height="56" />
        <h2 id="cta-heading" class="heading">Own your sign-in.</h2>
        <p class="text">
          Run Authora next to your apps in minutes, and keep your users, sessions and keys on a server you control.
        </p>
        <div class="actions">
          <VPButton tag="a" size="big" theme="brand" text="Get started →" :href="withBase('/tutorials/getting-started')" />
          <VPButton tag="a" size="big" theme="alt" text="Star on GitHub" href="https://github.com/DuttonAlan/Authora" />
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.cta-section {
  padding: 32px 0 96px;
}

.cta {
  position: relative;
  isolation: isolate;
  overflow: hidden;
  display: flex;
  flex-direction: column;
  align-items: center;
  padding: 64px 24px;
  border: 1px solid var(--authora-c-glass-border);
  border-radius: 28px;
  background: var(--vp-c-bg-soft);
  text-align: center;
}

.glow {
  position: absolute;
  inset: -40% -10% auto;
  z-index: -1;
  height: 140%;
  background:
    radial-gradient(40% 50% at 30% 30%, rgba(62, 99, 221, 0.35), transparent),
    radial-gradient(40% 50% at 70% 40%, rgba(43, 181, 160, 0.3), transparent);
  filter: blur(20px);
  opacity: var(--authora-aurora-opacity);
}

@media (prefers-reduced-motion: no-preference) {
  .glow {
    animation: breathe 8s ease-in-out infinite alternate;
  }

  .logo {
    animation: float 5s ease-in-out infinite;
  }
}

@keyframes breathe {
  to {
    transform: scale(1.15) rotate(6deg);
  }
}

@keyframes float {
  50% {
    transform: translateY(-6px);
  }
}

.logo {
  filter: drop-shadow(0 10px 24px var(--authora-c-brand-glow));
}

.heading {
  margin: 24px 0 0;
  color: var(--vp-c-text-1);
  font-size: clamp(2rem, 1.4rem + 2.4vw, 3.25rem);
  font-weight: 800;
  letter-spacing: -0.035em;
  line-height: 1.1;
}

.text {
  max-width: 32rem;
  margin: 16px 0 0;
  color: var(--vp-c-text-2);
  font-size: 17px;
  line-height: 27px;
}

.actions {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  justify-content: center;
  margin-top: 32px;
}
</style>
