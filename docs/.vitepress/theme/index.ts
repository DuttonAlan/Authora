import DefaultTheme from 'vitepress/theme'
import type { Theme } from 'vitepress'
import Mermaid from './Mermaid.vue'
import HomeAudiences from './home/HomeAudiences.vue'
import HomeCta from './home/HomeCta.vue'
import HomeDocs from './home/HomeDocs.vue'
import HomeHero from './home/HomeHero.vue'
import HomeMarquee from './home/HomeMarquee.vue'
import HomeScope from './home/HomeScope.vue'
import HomeStandards from './home/HomeStandards.vue'
import HomeStats from './home/HomeStats.vue'
import { reveal, spotlight } from './home/directives'
import './custom.css'
import './home/home.css'
import './home/minimal.css'

export default {
  extends: DefaultTheme,
  enhanceApp({ app }) {
    app.component('Mermaid', Mermaid)
    // The homepage (index.md) is built from these sections.
    app.component('HomeHero', HomeHero)
    app.component('HomeMarquee', HomeMarquee)
    app.component('HomeStats', HomeStats)
    app.component('HomeAudiences', HomeAudiences)
    app.component('HomeStandards', HomeStandards)
    app.component('HomeScope', HomeScope)
    app.component('HomeDocs', HomeDocs)
    app.component('HomeCta', HomeCta)
    app.directive('reveal', reveal)
    app.directive('spotlight', spotlight)
  },
} satisfies Theme
