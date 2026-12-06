<script setup lang="ts">
// Four numbers that sum up the project, counting up once when they scroll into view.
// The final values are rendered on the server, so without JavaScript they are simply there.
// Keep them in sync with HomeStandards.vue and docs/reference/standards.md.
import { onMounted, ref } from 'vue'
import { isStill, whenVisible } from './directives'

const stats = [
  { value: 48, label: 'conformance test modules', detail: 'passing on every pull request' },
  { value: 15, label: 'specifications', detail: 'OAuth, OpenID Connect, WebAuthn' },
  { value: 1, label: 'database to run', detail: 'PostgreSQL, next to one container' },
  { value: 0, label: 'tokens in the browser', detail: 'the admin interface keeps them on the server' },
]

const shown = ref(stats.map((stat) => stat.value))
const root = ref<HTMLElement>()

onMounted(() => {
  if (!root.value || isStill(root.value)) return
  shown.value = stats.map(() => 0)
  whenVisible(root.value, () => {
    const started = performance.now()
    const duration = 1400
    const tick = (now: number) => {
      const t = Math.min(1, (now - started) / duration)
      const eased = 1 - Math.pow(1 - t, 3)
      shown.value = stats.map((stat) => Math.round(stat.value * eased))
      if (t < 1) requestAnimationFrame(tick)
    }
    requestAnimationFrame(tick)
    // Background tabs pause animation frames; the real numbers must still arrive.
    setTimeout(() => (shown.value = stats.map((stat) => stat.value)), duration + 200)
  })
})
</script>

<template>
  <section class="home-container" aria-label="Authora in numbers">
    <dl ref="root" class="stats">
      <div v-for="(stat, index) in stats" :key="stat.label" v-reveal="index" class="stat">
        <dt class="label">{{ stat.label }}</dt>
        <dd class="value">
          <span aria-hidden="true">{{ shown[index] }}</span>
          <span class="visually-hidden">{{ stat.value }}</span>
        </dd>
        <dd class="detail">{{ stat.detail }}</dd>
      </div>
    </dl>
  </section>
</template>

<style scoped>
.stats {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  margin: 0 0 64px;
  border: 1px solid var(--vp-c-divider);
  border-radius: 20px;
  background: var(--vp-c-bg-soft);
  overflow: hidden;
}

.stat {
  display: flex;
  flex-direction: column;
  padding: 24px 20px;
  border-right: 1px solid var(--vp-c-divider);
  border-bottom: 1px solid var(--vp-c-divider);
}

.stat:nth-child(2n) {
  border-right: 0;
}

.stat:nth-child(n + 3) {
  border-bottom: 0;
}

/* The number reads first, the label under it. */
.label {
  order: 2;
  color: var(--vp-c-text-1);
  font-size: 15px;
  font-weight: 600;
  line-height: 22px;
}

.value {
  order: 1;
  margin: 0 0 4px;
  background: linear-gradient(135deg, var(--authora-c-grad-1), var(--authora-c-grad-3));
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
  font-size: clamp(2.5rem, 2rem + 2vw, 3.5rem);
  font-weight: 800;
  font-variant-numeric: tabular-nums;
  letter-spacing: -0.04em;
  line-height: 1;
}

.detail {
  order: 3;
  margin: 2px 0 0;
  color: var(--vp-c-text-2);
  font-size: 13px;
  line-height: 20px;
}

@media (min-width: 960px) {
  .stats {
    grid-template-columns: repeat(4, minmax(0, 1fr));
    margin-bottom: 96px;
  }

  .stat {
    padding: 32px 28px;
    border-bottom: 0;
  }

  .stat:nth-child(2n) {
    border-right: 1px solid var(--vp-c-divider);
  }

  .stat:last-child {
    border-right: 0;
  }
}
</style>
