<script setup lang="ts">
// A ticker of the specifications Authora implements, right under the hero. Decoration that repeats
// HomeStandards' list: it is hidden from screen readers, which read the full list there.
// Keep it in sync with HomeStandards.vue and docs/reference/standards.md.
const rows = [
  ['OAuth 2.1', 'RFC 7636 · PKCE', 'RFC 7009 · Revocation', 'RFC 7662 · Introspection', 'RFC 9207 · Issuer', 'RFC 8414 · Metadata', 'RFC 7517 · JWK', 'RFC 9457 · Problem Details'],
  ['OIDC Core 1.0', 'OIDC Discovery 1.0', 'RP-Initiated Logout 1.0', 'Back-Channel Logout 1.0', 'RFC 6238 · TOTP', 'WebAuthn Level 2 · Passkeys', 'RFC 8176 · AMR'],
]
</script>

<template>
  <section class="marquee-section" aria-hidden="true">
    <p class="label">Built on open standards</p>
    <div v-for="(row, index) in rows" :key="index" :class="['marquee', { reverse: index % 2 === 1 }]">
      <!-- Two copies side by side; the track moves by exactly one copy, so the loop has no seam. -->
      <div class="track">
        <template v-for="copy in 2" :key="copy">
          <span v-for="spec in row" :key="`${copy}-${spec}`" class="chip">{{ spec }}</span>
        </template>
      </div>
    </div>
  </section>
</template>

<style scoped>
.marquee-section {
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 8px 0 56px;
}

.label {
  margin: 0 0 8px;
  color: var(--vp-c-text-3);
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0.14em;
  line-height: 18px;
  text-align: center;
  text-transform: uppercase;
}

.marquee {
  overflow: hidden;
  mask-image: linear-gradient(to right, transparent, #000 12%, #000 88%, transparent);
}

.track {
  display: flex;
  gap: 12px;
  width: max-content;
}

.chip {
  flex: none;
  padding: 8px 16px;
  border: 1px solid var(--vp-c-divider);
  border-radius: 999px;
  background: var(--vp-c-bg-soft);
  color: var(--vp-c-text-2);
  font-family: var(--vp-font-family-mono);
  font-size: 13px;
  line-height: 20px;
  white-space: nowrap;
}

@media (prefers-reduced-motion: no-preference) {
  .track {
    animation: scroll 50s linear infinite;
  }

  .reverse .track {
    animation-direction: reverse;
    animation-duration: 60s;
  }

  .marquee:hover .track {
    animation-play-state: paused;
  }
}

/* Without motion the chips wrap and center instead of running off the edge. */
@media (prefers-reduced-motion: reduce) {
  .marquee {
    mask-image: none;
  }

  .track {
    flex-wrap: wrap;
    justify-content: center;
    width: auto;
    padding: 0 24px;
  }

  .chip:nth-child(n + 9) {
    display: none;
  }
}

@keyframes scroll {
  to {
    /* One copy plus the gap that follows it. */
    transform: translateX(calc(-50% - 6px));
  }
}
</style>
