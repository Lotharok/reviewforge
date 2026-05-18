# Profile: Vue.js Shared Library

Applies to Vue.js 3 shared libraries (packages) that are consumed by multiple applications.

Inherits all criteria from `base-vue.md`.

---

## Architecture Overview

```
packages/{lib-name}/
├── src/
│   ├── index.ts                    # Main entry point (public API)
│   ├── components/
│   │   ├── index.ts               # Component barrel export
│   │   └── {ComponentName}/
│   │       ├── {ComponentName}.vue
│   │       ├── index.ts           # Component export
│   │       ├── {ComponentName}.test.ts
│   │       └── {ComponentName}.story.vue
│   ├── composables/
│   │   ├── index.ts
│   │   └── use{Name}.ts
│   └── i18n/                      # If library provides i18n
│       └── index.ts
├── dist/                          # Build output
├── vite.config.ts
├── tsconfig.json
├── histoire.config.ts             # Component documentation
└── package.json
```

---

## Package Exports (BLOCKER)

### Granular Export Configuration
```json
// ✅ package.json with multiple entry points for tree-shaking
{
   "name": "@b2b2c/vue-shared",
   "type": "module",
   "main": "./dist/index.js",
   "module": "./dist/index.js",
   "types": "./dist/index.d.ts",
   "exports": {
      ".": {
         "import": "./dist/index.js",
         "types": "./dist/index.d.ts"
      },
      "./components": {
         "import": "./dist/components/index.js",
         "types": "./dist/components/index.d.ts"
      },
      "./components/*": {
         "import": "./dist/components/*/index.js",
         "types": "./dist/components/*/index.d.ts"
      },
      "./composables": {
         "import": "./dist/composables/index.js",
         "types": "./dist/composables/index.d.ts"
      },
      "./i18n": {
         "import": "./dist/i18n/index.js",
         "types": "./dist/i18n/index.d.ts"
      },
      "./style.css": "./dist/style.css",
      "./package.json": "./package.json"
   },
   "sideEffects": [
      "**/*.css"
   ]
}
```

### Missing Exports
```typescript
// ❌ BLOCKER: Component not exported
// src/components/AlertMessage/AlertMessage.vue exists
// but not exported in src/components/index.ts

// ✅ All public components must be exported
// src/components/index.ts
export { AlertMessage } from './AlertMessage'
export { LottiePlayer } from './LottiePlayer'

// src/index.ts (main entry)
export * from './components'
export * from './composables'
```

---

## Component Structure (BLOCKER/IMPROVEMENT)

### Component Folder Pattern
```
// ✅ Each component in its own folder
src/components/AlertMessage/
├── AlertMessage.vue          # Component implementation
├── index.ts                  # Export (named + default)
├── AlertMessage.test.ts      # Unit tests
└── AlertMessage.story.vue    # Histoire story
```

### Component Index Export
```typescript
// ✅ src/components/AlertMessage/index.ts
export { default as AlertMessage } from './AlertMessage.vue'
export { default } from './AlertMessage.vue'
```

### Typed Props with Defaults
```vue
<!-- ✅ Fully typed props with defaults -->
<script setup lang="ts">
interface Props {
   type?: 'info' | 'success' | 'warning' | 'error'
   title?: string
   text?: string
}

const props = withDefaults(defineProps<Props>(), {
   type: 'info',
   title: '',
   text: '',
})
</script>
```

### Prop Validation
```vue
<script setup lang="ts">
interface Props {
   src: string  // Required
   width?: string | number
   height?: string | number
}

const props = withDefaults(defineProps<Props>(), {
   width: '100%',
   height: '100%',
})

// ✅ Runtime validation for required props
if (!props.src) {
   console.warn('[LottiePlayer] src prop is required')
}
</script>
```

---

## Dependencies (BLOCKER)

### Peer Dependencies for Framework
```json
// ✅ Vue and related packages as peer dependencies
{
   "peerDependencies": {
      "vue": "^3.5.0",
      "pinia": "^2.3.0",
      "i18next": "^23.0.0 || ^24.0.0 || ^25.0.0",
      "i18next-vue": "^5.0.0"
   },
   "peerDependenciesMeta": {
      "pinia": { "optional": true },
      "i18next": { "optional": true },
      "i18next-vue": { "optional": true }
   }
}
```

### No Bundled Framework Dependencies
```json
// ❌ BLOCKER: Vue bundled into library
{
   "dependencies": {
      "vue": "^3.5.0"  // WRONG - will cause duplicate Vue
   }
}

// ✅ Vue as peer dependency
{
   "peerDependencies": {
      "vue": "^3.5.0"
   },
   "devDependencies": {
      "vue": "^3.5.0"  // For development/testing only
   }
}
```

### External Configuration in Vite
```typescript
// ✅ vite.config.ts - externalize peer deps
export default defineConfig({
   build: {
      lib: {
         entry: {
            index: resolve(__dirname, 'src/index.ts'),
            'components/index': resolve(__dirname, 'src/components/index.ts'),
         },
         formats: ['es'],
      },
      rollupOptions: {
         external: [
            'vue',
            'pinia',
            'i18next',
            'i18next-vue',
            'i18next-http-backend',
            /^@lottiefiles\/.*/,
         ],
         output: {
            preserveModules: true,
            preserveModulesRoot: 'src',
         },
      },
   },
})
```

---

## Build Configuration (BLOCKER)

### ESM Only Output
```typescript
// ✅ Modern ESM-only build
export default defineConfig({
   build: {
      lib: {
         formats: ['es'],  // No UMD/CJS
      },
      rollupOptions: {
         output: {
            preserveModules: true,  // Tree-shaking friendly
            entryFileNames: '[name].js',
         },
      },
   },
})
```

### Type Definitions Generation
```typescript
// ✅ Generate .d.ts files
import dts from 'vite-plugin-dts'

export default defineConfig({
   plugins: [
      vue(),
      dts({
         include: ['src/**/*.ts', 'src/**/*.vue'],
         exclude: ['**/*.test.ts', '**/*.story.vue'],
      }),
   ],
})
```

### CSS Handling
```typescript
// ✅ Single CSS file output
export default defineConfig({
   build: {
      cssCodeSplit: false,  // All CSS in style.css
   },
})
```

---

## Testing (BLOCKER)

### Unit Test Requirements
```typescript
// ✅ Test file co-located with component
// src/components/AlertMessage/AlertMessage.test.ts
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'

import AlertMessage from './AlertMessage.vue'

describe('AlertMessage', () => {
   it('renders with default props', () => {
      const wrapper = mount(AlertMessage)
      expect(wrapper.find('section').exists()).toBe(true)
   })

   it('applies type class correctly', () => {
      const wrapper = mount(AlertMessage, {
         props: { type: 'error' },
      })
      expect(wrapper.classes()).toContain('alert--error')
   })

   it('displays title and text', () => {
      const wrapper = mount(AlertMessage, {
         props: {
            title: 'Test Title',
            text: 'Test message',
         },
      })
      expect(wrapper.find('h3').text()).toBe('Test Title')
      expect(wrapper.find('p').text()).toBe('Test message')
   })
})
```

### Coverage Thresholds
```typescript
// ✅ vitest.config.ts with coverage requirements
export default defineConfig({
   test: {
      coverage: {
         provider: 'v8',
         reporter: ['text', 'html', 'json-summary'],
         thresholds: {
            statements: 90,
            branches: 85,
            functions: 90,
            lines: 90,
         },
         exclude: [
            '**/*.test.ts',
            '**/*.story.vue',
            '**/index.ts',
         ],
      },
   },
})
```

### Test Coverage Requirements

| Component Type | Line Coverage | Branch Coverage |
|----------------|---------------|-----------------|
| UI Components | >= 90% | >= 85% |
| Composables | >= 95% | >= 90% |
| Utilities | >= 95% | >= 90% |

---

## Component Documentation (IMPROVEMENT)

### Histoire Stories
```vue
<!-- ✅ src/components/AlertMessage/AlertMessage.story.vue -->
<script setup lang="ts">
import AlertMessage from './AlertMessage.vue'
</script>

<template>
   <Story title="Components/AlertMessage" :layout="{ type: 'grid', width: '100%' }">
      <Variant title="Info (Default)">
         <AlertMessage
            type="info"
            title="Information"
            text="This is an informational message."
         />
      </Variant>

      <Variant title="Success">
         <AlertMessage
            type="success"
            title="Success"
            text="Operation completed successfully."
         />
      </Variant>

      <Variant title="Warning">
         <AlertMessage
            type="warning"
            title="Warning"
            text="Please review before proceeding."
         />
      </Variant>

      <Variant title="Error">
         <AlertMessage
            type="error"
            title="Error"
            text="An error occurred. Please try again."
         />
      </Variant>
   </Story>
</template>

<docs lang="md">
# AlertMessage

Displays contextual alert messages with different severity levels.

## Props

| Prop | Type | Default | Description |
|------|------|---------|-------------|
| type | `'info' \| 'success' \| 'warning' \| 'error'` | `'info'` | Alert severity |
| title | `string` | `''` | Alert heading |
| text | `string` | `''` | Alert body text |

## Usage

```vue
<AlertMessage
   type="success"
   title="Saved"
   text="Your changes have been saved."
/>
```
</docs>
```

### Histoire Configuration
```typescript
// ✅ histoire.config.ts
import { defineConfig } from 'histoire'
import { HstVue } from '@histoire/plugin-vue'

export default defineConfig({
   plugins: [HstVue()],
   storyMatch: ['**/*.story.vue'],
   tree: {
      groups: [
         { id: 'components', title: 'Components' },
         { id: 'composables', title: 'Composables' },
      ],
   },
})
```

---

## Composables (IMPROVEMENT)

### Composable Structure
```typescript
// ✅ src/composables/useAsync.ts
import { ref } from 'vue'
import type { Ref } from 'vue'

interface UseAsyncReturn<T> {
   data: Ref<T | null>
   error: Ref<string | null>
   isLoading: Ref<boolean>
   execute: (...args: unknown[]) => Promise<void>
}

export function useAsync<T>(
   asyncFn: (...args: unknown[]) => Promise<T>
): UseAsyncReturn<T> {
   const data = ref<T | null>(null) as Ref<T | null>
   const error = ref<string | null>(null)
   const isLoading = ref(false)

   async function execute(...args: unknown[]): Promise<void> {
      isLoading.value = true
      error.value = null
      try {
         data.value = await asyncFn(...args)
      } catch (e) {
         error.value = e instanceof Error ? e.message : 'Unknown error'
      } finally {
         isLoading.value = false
      }
   }

   return { data, error, isLoading, execute }
}
```

### Composable Cleanup
```typescript
// ✅ Composables must clean up side effects
export function useEventListener(
   target: EventTarget,
   event: string,
   handler: EventListener
): void {
   onMounted(() => {
      target.addEventListener(event, handler)
   })

   onUnmounted(() => {
      target.removeEventListener(event, handler)
   })
}
```

---

## i18n Utilities (IMPROVEMENT)

### Safe Language Change
```typescript
// ✅ src/i18n/index.ts
import i18next from 'i18next'
import Backend from 'i18next-http-backend'
import I18NextVue from 'i18next-vue'
import type { App } from 'vue'

const DEFAULT_LANGUAGE = 'es-mx'

export const i18nextPromise = i18next.use(Backend).init({
   lng: DEFAULT_LANGUAGE,
   fallbackLng: DEFAULT_LANGUAGE,
   interpolation: { escapeValue: false },
})

export async function changeLanguageSafe(
   language: string,
   fallbackLang: string = DEFAULT_LANGUAGE
): Promise<void> {
   try {
      await i18next.changeLanguage(language)
   } catch (error) {
      console.warn(`Failed to change to ${language}, falling back to ${fallbackLang}`)
      await i18next.changeLanguage(fallbackLang)
   }
}

export function isI18nextReady(): boolean {
   return i18next.isInitialized
}

export function getCurrentLanguage(): string {
   return i18next.language
}

export default async function (
   app: App,
   i18Path: string,
   i18Version: string,
   isDebug: boolean
): Promise<void> {
   await i18nextPromise

   i18next.options.backend = {
      loadPath: `${i18Path}/{{lng}}/{{ns}}.json?v=${i18Version}`,
   }

   app.use(I18NextVue, { i18next })
}
```

---

## Breaking Changes (BLOCKER)

### Semantic Versioning Compliance
```typescript
// ❌ BLOCKER: Breaking change without major version bump

// v1.2.0 - Original
export interface AlertProps {
   type: 'info' | 'warning' | 'error'
}

// v1.3.0 - BREAKING: Removed type option
export interface AlertProps {
   type: 'info' | 'warning'  // Removed 'error'
}

// ✅ Major version for breaking changes
// v2.0.0 - Breaking change documented
export interface AlertProps {
   type: 'info' | 'warning'
   severity?: 'error'  // New prop for errors
}
```

### Deprecation Cycle
```typescript
// ✅ Deprecate before removing
/**
 * @deprecated Use `AlertMessage` instead. Will be removed in v3.0.
 */
export { default as Alert } from './AlertMessage.vue'
```

---

## Consumer Documentation (BLOCKER)

### README Requirements
```markdown
# @b2b2c/vue-shared

Shared Vue 3 components and utilities.

## Installation

```bash
pnpm add @b2b2c/vue-shared
```

## Usage

### Import Styles (Required)

```typescript
// main.ts
import '@b2b2c/vue-shared/style.css'
```

### Import Components

```vue
<script setup lang="ts">
// Import specific components (recommended for tree-shaking)
import { AlertMessage } from '@b2b2c/vue-shared/components/AlertMessage'

// Or import from components barrel
import { AlertMessage, LottiePlayer } from '@b2b2c/vue-shared/components'
</script>
```

### i18n Setup

```typescript
import i18n from '@b2b2c/vue-shared/i18n'

await i18n(app, '/locales', '1.0.0', false)
```
```

---

## Checklist

### Before Publishing

- [ ] All components have unit tests with >= 90% coverage
- [ ] All components have Histoire stories
- [ ] All public APIs are exported in index.ts
- [ ] package.json exports field configured correctly
- [ ] Vue/Pinia/i18next as peer dependencies (not bundled)
- [ ] Types generated (.d.ts files)
- [ ] ESM-only output with preserveModules
- [ ] README with installation and usage examples
- [ ] Breaking changes require major version bump
- [ ] Deprecated APIs documented with migration path
