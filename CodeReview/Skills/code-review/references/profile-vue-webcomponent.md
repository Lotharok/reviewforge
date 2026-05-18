# Profile: Vue.js Web Component

Applies to Vue.js 3 Web Components (Custom Elements) that can be used in any HTML page, including legacy systems without Vue.

Inherits applicable criteria from `base-vue.md` (excludes Pinia-specific rules).

---

## Architecture Overview

```
wc-{name}/
├── src/
│   ├── index.ts                      # Entry point - custom element registration
│   ├── factory.ts                    # Factory API for programmatic usage
│   ├── {Name}Element.ce.vue          # Root custom element (*.ce.vue pattern)
│   ├── components/                   # Internal Vue components
│   ├── composables/                  # Composition API logic
│   │   ├── use{Name}Controller.ts   # Main orchestrator
│   │   ├── use{Name}State.ts        # Reactive state
│   │   ├── use{Name}Api.ts          # HTTP requests
│   │   ├── use{Name}Actions.ts      # Action handlers
│   │   ├── use{Name}Emitters.ts     # Event emissions
│   │   └── use{Name}Props.ts        # Props parsing
│   ├── types/                        # TypeScript interfaces
│   ├── constants/                    # Global constants
│   ├── i18n/                         # Translations (embedded)
│   │   ├── index.ts
│   │   └── translations.ts
│   └── styles/                       # CSS for Shadow DOM
│       ├── index.ts                  # CSS aggregator
│       ├── variables.css             # CSS Variables (theming API)
│       └── base.css                  # Component styles
├── dev/
│   └── index.html                    # Development playground
├── dist/                             # Built output (ES + UMD)
├── vite.config.ts
├── package.json
└── tsconfig.json
```

---

## Key Differences from Vue Apps/Libraries

| Aspect | Vue App/Library | Web Component |
|--------|-----------------|---------------|
| State Management | Pinia stores | Composables only |
| Styling | Scoped CSS | Shadow DOM + CSS Variables |
| Props | Objects/primitives | JSON strings (HTML attributes) |
| Events | Vue emits | CustomEvent DOM events |
| Dependencies | Vue as peer dep | Vue bundled inside |
| Output | ESM only | ESM + UMD |
| Consumer | Vue apps | Any HTML page |

---

## Custom Element Setup (BLOCKER)

### File Naming Convention
```
// ❌ BLOCKER: Regular .vue file for custom element root
src/CommissionElement.vue

// ✅ .ce.vue suffix indicates custom element
src/CommissionElement.ce.vue
```

### Custom Element Registration
```typescript
// ✅ src/index.ts - Standard registration pattern
import { defineCustomElement } from 'vue'
import CommissionElement from './CommissionElement.ce.vue'
import { combinedCSS, componentStyles } from './styles'

// Create custom element class with styles
const CommissionComponentCE = defineCustomElement(CommissionElement, {
   styles: [combinedCSS, ...componentStyles],
})

// Registration function with default tag name
export function register(tagName = 'wc-commission'): void {
   if (!customElements.get(tagName)) {
      customElements.define(tagName, CommissionComponentCE)
   }
}

// Auto-register on import
register()

// Export for programmatic use
export { CommissionComponentCE }
export type * from './types'
export { CommissionComponent } from './factory'
```

### Vite Configuration
```typescript
// ✅ vite.config.ts - Critical custom element settings
import vue from '@vitejs/plugin-vue'
import dts from 'vite-plugin-dts'

export default defineConfig({
   plugins: [
      vue({
         customElement: true,  // CRITICAL: Enables Web Component mode
      }),
      dts({
         include: ['src/**/*.ts', 'src/**/*.vue'],
         exclude: ['**/*.test.ts', 'dev/**'],
      }),
   ],

   build: {
      lib: {
         entry: 'src/index.ts',
         name: 'WcCommission',
         fileName: (format) => `wc-commission.${format}.js`,
         formats: ['es', 'umd'],  // Both modern and legacy
      },
      rollupOptions: {
         output: {
            inlineDynamicImports: true,  // Single file bundle
            assetFileNames: (info) => {
               if (info.names?.[0]?.endsWith('.css')) {
                  return 'wc-commission.css'
               }
               return 'assets/[name]-[hash][extname]'
            },
         },
      },
      cssCodeSplit: false,  // Single CSS file
   },
})
```

### Missing customElement: true
```typescript
// ❌ BLOCKER: Web Component without customElement flag
vue()  // Default - won't work as custom element

// ✅ Must enable custom element mode
vue({
   customElement: true,
})
```

---

## Props Handling (BLOCKER)

### JSON Serialization for Complex Props
HTML attributes are always strings. Complex objects must be JSON-encoded:

```typescript
// ✅ src/composables/useCommissionProps.ts
interface CommissionProps {
   apiUrl?: string
   authorization?: string
   locale?: string
   requestBase?: CommissionRequestBase | string   // JSON string or object
   config?: CommissionConfigApp | string          // JSON string or object
   products?: CommissionRequestProduct[] | string // JSON string or array
}

const parseJsonProp = <T>(value: T | string | undefined, fallback: T): T => {
   if (typeof value === 'string') {
      try {
         return JSON.parse(value) as T
      } catch {
         console.warn(`[WC] Failed to parse prop: ${value}`)
         return fallback
      }
   }
   return value ?? fallback
}

export function useCommissionProps(props: CommissionProps) {
   const parsedRequestBase = computed(() =>
      parseJsonProp(props.requestBase, {} as CommissionRequestBase)
   )

   const parsedConfig = computed(() =>
      parseJsonProp(props.config, {} as CommissionConfigApp)
   )

   const parsedProducts = computed(() =>
      parseJsonProp(props.products, [] as CommissionRequestProduct[])
   )

   return { parsedRequestBase, parsedConfig, parsedProducts }
}
```

### Props Without JSON Parsing
```typescript
// ❌ BLOCKER: Expecting objects directly from attributes
const props = defineProps<{
   config: CommissionConfig  // Will receive "[object Object]" string!
}>()

// ✅ Accept string | object and parse
const props = defineProps<{
   config?: CommissionConfig | string
}>()
const parsedConfig = computed(() => parseJsonProp(props.config, {}))
```

### HTML Attribute Usage
```html
<!-- ✅ Attribute form (JSON strings) -->
<wc-commission
   api-url="https://api.example.com"
   authorization="Bearer token"
   request-base='{"AffiliateId": 1217, "Currency": "MXN"}'
   config='{"AllowInmediateDiscount": true}'
></wc-commission>
```

---

## Events Emission (BLOCKER)

### Typed Event Interface
```typescript
// ✅ src/composables/useCommissionEmitters.ts
export interface CommissionEmit {
   (event: 'commission-change', payload: CommissionChangeEvent): void
   (event: 'service-charge-change', payload: ServiceChargeChangeEvent): void
   (event: 'total-change', payload: TotalChangeEvent): void
   (event: 'error', payload: { code: string; message: string }): void
   (event: 'loading-change', payload: boolean): void
   (event: 'ready', payload: ReadyEvent): void
}

export function useCommissionEmitters(emit: CommissionEmit) {
   function emitTotalChange(totals: TotalChangeEvent): void {
      emit('total-change', totals)
   }

   function emitError(code: string, message: string): void {
      emit('error', { code, message })
   }

   function emitReady(result: ReadyEvent): void {
      emit('ready', result)
   }

   return { emitTotalChange, emitError, emitReady }
}
```

### Event Detail Array Unwrapping
Vue wraps custom element event details in arrays. Factory must handle:

```typescript
// ✅ src/factory.ts - Event handling
const extractDetail = <T>(event: CustomEvent): T => {
   const detail = event.detail
   return Array.isArray(detail) ? detail[0] : detail
}

on<K extends keyof CommissionEvents>(
   eventName: K,
   handler: (data: CommissionEvents[K]) => void
): void {
   this.element.addEventListener(eventName, ((event: CustomEvent) => {
      handler(extractDetail(event))
   }) as EventListener)
}
```

### Missing Event Types
```typescript
// ❌ IMPROVEMENT: Untyped events
emit('change', data)  // What's the payload shape?

// ✅ Fully typed events
export interface CommissionEmit {
   (event: 'change', payload: { type: string; value: number }): void
}
```

---

## State Management (IMPROVEMENT)

### Composable-Only State (No Pinia)
Web Components should be self-contained without external state dependencies:

```typescript
// ✅ src/composables/useCommissionState.ts
export function useCommissionState() {
   // Reactive state
   const commissionRows = ref<CommissionRow[]>([])
   const isRequesting = ref(false)
   const hasError = ref(false)
   const errorMessage = ref<string | null>(null)

   // Computed
   const totalCommission = computed(() => {
      return commissionRows.value.reduce((sum, row) => sum + row.amount, 0)
   })

   const hasData = computed(() => commissionRows.value.length > 0)

   // Actions
   function setCommissionRows(rows: CommissionRow[]): void {
      commissionRows.value = rows
   }

   function clearState(): void {
      commissionRows.value = []
      hasError.value = false
      errorMessage.value = null
   }

   return {
      // State
      commissionRows: readonly(commissionRows),
      isRequesting,
      hasError,
      errorMessage,
      // Computed
      totalCommission,
      hasData,
      // Actions
      setCommissionRows,
      clearState,
   }
}
```

### Controller Pattern
```typescript
// ✅ src/composables/useCommissionController.ts - Orchestrator
export function useCommissionController(
   props: CommissionProps,
   emit: CommissionEmit,
   t: (key: string) => string
) {
   // 1. Parse props
   const { parsedConfig, parsedProducts } = useCommissionProps(props)

   // 2. Initialize state
   const state = useCommissionState()

   // 3. Setup API
   const api = useCommissionApi(props.apiUrl, props.authorization)

   // 4. Setup emitters
   const emitters = useCommissionEmitters(emit)

   // 5. Create actions
   const actions = useCommissionActions(state, api, emitters)

   // 6. Initialize on mount
   onMounted(async () => {
      await actions.initialize(parsedProducts.value)
      emitters.emitReady({ success: true })
   })

   return {
      ...state,
      ...actions,
   }
}
```

---

## Shadow DOM Styling (BLOCKER)

### CSS Variables for Theming API
```css
/* ✅ src/styles/variables.css */

/* Public API - Host can override these */
:host {
   /* Primary colors */
   --agency-primary: #5c469c;
   --agency-primary-hover: #4a3880;
   --agency-primary-text: #ffffff;

   /* Surfaces */
   --agency-surface: #ffffff;
   --agency-surface-alt: #f8f9fa;
   --agency-surface-muted: #e9ecef;

   /* Text */
   --agency-text: #212529;
   --agency-text-muted: #6c757d;

   /* Borders */
   --agency-border: #dee2e6;
   --agency-border-strong: #adb5bd;

   /* Radius */
   --agency-radius-sm: 4px;
   --agency-radius-md: 8px;

   /* Typography */
   --agency-font-family: system-ui, -apple-system, sans-serif;
}

/* Internal implementation variables with fallbacks */
:host {
   --_primary: var(--agency-primary, #5c469c);
   --_surface: var(--agency-surface, #ffffff);
   --_text: var(--agency-text, #212529);
   --_border: var(--agency-border, #dee2e6);
   --_radius: var(--agency-radius-md, 8px);
   --_font: var(--agency-font-family, system-ui);
}
```

### Using Internal Variables in Components
```css
/* ✅ src/styles/base.css */
.commission-table {
   background: var(--_surface);
   color: var(--_text);
   border: 1px solid var(--_border);
   border-radius: var(--_radius);
   font-family: var(--_font);
}

.button-primary {
   background: var(--_primary);
   color: var(--agency-primary-text, #fff);
}

.button-primary:hover {
   background: var(--agency-primary-hover, #4a3880);
}
```

### Style Injection
```typescript
// ✅ src/styles/index.ts
import baseCSS from './base.css?inline'
import variablesCSS from './variables.css?inline'

export const combinedCSS = `${variablesCSS}\n${baseCSS}`

// In index.ts
const CommissionComponentCE = defineCustomElement(CommissionElement, {
   styles: [combinedCSS],
})
```

### Host Theming Usage
```css
/* Consumer can override variables */
wc-commission {
   --agency-primary: #1a5276;
   --agency-surface: #2c3e50;
   --agency-text: #ecf0f1;
}

/* Or use CSS parts if exposed */
wc-commission::part(table-header) {
   background: navy;
}
```

### Missing :host Styles
```css
/* ❌ BLOCKER: Styles won't apply in Shadow DOM */
.commission-wrapper {
   font-family: Arial;
}

/* ✅ Use :host for root element styling */
:host {
   display: block;
   font-family: var(--_font);
}
```

---

## Factory API (IMPROVEMENT)

### Programmatic Usage Without Vue Knowledge
```typescript
// ✅ src/factory.ts
export interface CommissionComponentInstance {
   element: HTMLElement
   on<K extends keyof CommissionEvents>(
      eventName: K,
      handler: (data: CommissionEvents[K]) => void
   ): void
   off(eventName: string, handler: EventListener): void
   addProduct(product: CommissionRequestProduct): void
   removeProduct(productId: string): void
   getFormData(): FormData
   destroy(): void
}

export const CommissionComponent = {
   create(
      container: string | HTMLElement,
      options: CommissionFactoryOptions
   ): CommissionComponentInstance {
      const targetElement =
         typeof container === 'string'
            ? document.querySelector(container)
            : container

      if (!targetElement) {
         throw new Error(`Container not found: ${container}`)
      }

      // Create element
      const element = document.createElement('wc-commission')

      // Set attributes
      if (options.apiUrl) element.setAttribute('api-url', options.apiUrl)
      if (options.authorization) element.setAttribute('authorization', options.authorization)
      if (options.locale) element.setAttribute('locale', options.locale)
      if (options.requestBase) {
         element.setAttribute('request-base', JSON.stringify(options.requestBase))
      }
      if (options.config) {
         element.setAttribute('config', JSON.stringify(options.config))
      }
      if (options.products) {
         element.setAttribute('products', JSON.stringify(options.products))
      }

      // Mount
      targetElement.appendChild(element)

      return {
         element,
         on(eventName, handler) {
            element.addEventListener(eventName, ((event: CustomEvent) => {
               handler(extractDetail(event))
            }) as EventListener)
         },
         off(eventName, handler) {
            element.removeEventListener(eventName, handler)
         },
         addProduct(product) {
            (element as any).addProduct(product)
         },
         removeProduct(productId) {
            (element as any).removeProduct(productId)
         },
         getFormData() {
            return (element as any).getFormData()
         },
         destroy() {
            element.remove()
         },
      }
   },
}
```

### Usage Example
```typescript
// Consumer code (no Vue knowledge needed)
import { CommissionComponent } from '@b2b2c/wc-commission'

const commission = CommissionComponent.create('#container', {
   apiUrl: 'https://api.example.com',
   authorization: 'Bearer token',
   config: { AllowInmediateDiscount: true },
   products: [{ productId: '123', price: 100 }],
})

commission.on('total-change', (data) => {
   console.log('New total:', data.publicFare)
})

commission.on('error', (error) => {
   console.error('Error:', error.message)
})

// Later
commission.destroy()
```

---

## Exposed Methods (IMPROVEMENT)

### defineExpose for Public API
```typescript
// ✅ CommissionElement.ce.vue
<script setup lang="ts">
const { addProduct, removeProduct, getFormData, refresh } = useCommissionController(props, emit, t)

// Expose methods to be callable from outside
defineExpose({
   addProduct,
   removeProduct,
   getFormData,
   refresh,
})
</script>
```

### Calling Exposed Methods
```typescript
// From JavaScript
const element = document.querySelector('wc-commission')
element.addProduct({ productId: '123', price: 100 })

const formData = element.getFormData()
```

---

## i18n (Embedded Translations)

### Self-Contained Translations
```typescript
// ✅ src/i18n/translations.ts
export const translations: Record<string, Record<string, string>> = {
   'es-mx': {
      'commission.title': 'Comisión',
      'commission.total': 'Total',
      'commission.apply': 'Aplicar',
      'error.network': 'Error de conexión',
   },
   'en-us': {
      'commission.title': 'Commission',
      'commission.total': 'Total',
      'commission.apply': 'Apply',
      'error.network': 'Connection error',
   },
}

// ✅ src/i18n/index.ts
import { translations } from './translations'

export function createTranslator(locale: string) {
   const currentLocale = translations[locale] ? locale : 'es-mx'

   return function t(key: string): string {
      return translations[currentLocale]?.[key] ?? key
   }
}
```

### Usage in Component
```typescript
const props = defineProps<{ locale?: string }>()
const t = createTranslator(props.locale ?? 'es-mx')
```

---

## Package Distribution (BLOCKER)

### package.json Exports
```json
{
   "name": "@b2b2c/wc-commission",
   "version": "1.0.0",
   "type": "module",
   "main": "./dist/wc-commission.umd.js",
   "module": "./dist/wc-commission.es.js",
   "types": "./dist/index.d.ts",
   "exports": {
      ".": {
         "types": "./dist/index.d.ts",
         "import": "./dist/wc-commission.es.js",
         "require": "./dist/wc-commission.umd.js"
      },
      "./style.css": "./dist/wc-commission.css"
   },
   "files": ["dist", "README.md"],
   "sideEffects": false
}
```

### Vue NOT as Peer Dependency
```json
// ❌ BLOCKER for Web Components: Vue as peer dep
{
   "peerDependencies": {
      "vue": "^3.5.0"  // Consumer must have Vue - defeats purpose
   }
}

// ✅ Vue bundled inside (no peer dep)
{
   "dependencies": {},
   "devDependencies": {
      "vue": "^3.5.0"  // Only for development
   }
}
```

---

## Testing (IMPROVEMENT)

### Testing Custom Elements
```typescript
// ✅ src/__tests__/CommissionElement.test.ts
import { describe, expect, it, vi } from 'vitest'

describe('wc-commission', () => {
   it('registers custom element', () => {
      expect(customElements.get('wc-commission')).toBeDefined()
   })

   it('renders with default props', async () => {
      const element = document.createElement('wc-commission')
      document.body.appendChild(element)

      await new Promise(resolve => setTimeout(resolve, 0))

      expect(element.shadowRoot).toBeDefined()
      expect(element.shadowRoot?.querySelector('.commission-wrapper')).toBeDefined()

      element.remove()
   })

   it('parses JSON props correctly', async () => {
      const element = document.createElement('wc-commission')
      element.setAttribute('config', '{"AllowDiscount": true}')
      document.body.appendChild(element)

      await new Promise(resolve => setTimeout(resolve, 0))

      // Verify parsed config is used
      element.remove()
   })

   it('emits events correctly', async () => {
      const element = document.createElement('wc-commission')
      const handler = vi.fn()

      element.addEventListener('ready', handler)
      document.body.appendChild(element)

      await new Promise(resolve => setTimeout(resolve, 100))

      expect(handler).toHaveBeenCalled()
      element.remove()
   })
})
```

---

## Checklist

### Before Publishing

- [ ] Root component uses `.ce.vue` suffix
- [ ] Vite config has `customElement: true`
- [ ] Complex props accept `string | Object` and parse JSON
- [ ] Events are typed with `CommissionEmit` interface
- [ ] CSS Variables defined in `:host` for theming API
- [ ] Styles use internal `--_` variables with fallbacks
- [ ] Factory API provided for non-Vue consumers
- [ ] Public methods exposed via `defineExpose`
- [ ] Vue bundled inside (not peer dependency)
- [ ] Both ESM and UMD outputs configured
- [ ] i18n translations embedded (not external)
- [ ] README documents attribute names and events
