# Profile: Vue.js Frontend Application

Applies to Vue.js 3 frontend applications (microfrontends) in the monorepo.

Inherits all criteria from `base-vue.md`.

---

## Architecture Overview

```
@apps/{app-name}/src/
├── {feature}/                    # Feature modules
│   ├── components/              # UI components
│   ├── composables/             # Reusable reactive logic
│   ├── services/                # API & business logic classes
│   ├── stores/                  # Pinia stores
│   └── types/                   # Feature-specific types
├── utils/                       # Shared utilities
├── config.env.ts               # Build-time configuration
├── config.window.ts            # Runtime configuration
├── global.ts                   # Global type declarations
├── main.ts                     # Application entry
└── App.vue                     # Root component
```

---

## Development vs Production Files (NOT BLOCKER)

### index.html in Vite Projects

The `index.html` file at the root of Vite apps is **for local development only**. In production, HTML is generated/served from the backend (ASP.NET MVC, Node.js, etc.) with environment-specific configurations.

**The following are NOT blockers in index.html:**

```html
<!-- ✅ OK: Test/dev environment URLs -->
<script src="https://test-cdn.example.com/component.js"></script>

<!-- ✅ OK: Debug/development scripts -->
<script src="https://localhost:3000/debug-tools.js"></script>

<!-- ✅ OK: Mock service workers for development -->
<script>navigator.serviceWorker.register('/mockServiceWorker.js')</script>

<!-- ✅ OK: Hardcoded dev configurations -->
<script>window.__DEV_CONFIG__ = { apiUrl: 'http://localhost:5000' }</script>
```

**What IS a blocker (in source code, not index.html):**

```typescript
// ❌ BLOCKER: Hardcoded URLs in source code that gets bundled
const API_URL = 'https://test-api.example.com'  // Should use configEnv

// ✅ Use configuration
const API_URL = configEnv.ApiUrl
```

### Files Typically Development-Only

| File | Purpose | Production Source |
|------|---------|-------------------|
| `index.html` | Vite dev server entry | Backend view/template |
| `public/mockServiceWorker.js` | MSW for API mocking | Not deployed |
| `.env.development` | Dev environment vars | CI/CD secrets |
| `vite.config.ts` | Build configuration | Build pipeline only |

---

## Project Structure (BLOCKER/IMPROVEMENT)

### Feature-Based Organization
```
// ❌ BLOCKER: Flat structure mixing concerns
src/
├── components/
│   ├── FlightCard.vue
│   ├── FlightFilters.vue
│   ├── HotelCard.vue
│   └── HotelFilters.vue
├── stores/
│   ├── flightStore.ts
│   └── hotelStore.ts

// ✅ Feature-based organization
src/
├── flights/
│   ├── components/
│   │   ├── FlightCard.vue
│   │   └── FlightFilters.vue
│   ├── services/
│   │   └── FlightService.ts
│   └── stores/
│       └── useFlightStore.ts
├── hotels/
│   ├── components/
│   ├── services/
│   └── stores/
```

### Workspace Package Boundaries
```typescript
// ❌ BLOCKER: Importing from package internals
import { helper } from '@pnpmworkspace/vue-utils/src/internal/helper'

// ✅ Import from package exports only
import { helper } from '@pnpmworkspace/vue-utils'
```

### Circular Dependencies Between Packages
```
// ❌ BLOCKER: Circular imports
// @apps/list imports from @apps/review
// @apps/review imports from @apps/list

// ✅ Extract shared code to packages/
// Both apps import from @pnpmworkspace/types
```

---

## State Management (BLOCKER/IMPROVEMENT)

### Dual Store Pattern
For complex features, separate data from workflow/selection state:

```typescript
// ✅ Data Store - API responses, entities, loading states
export const useFlightDataStore = defineStore('flightData', {
   state: (): FlightDataState => ({
      departureFlights: [],
      returningFlights: [],
      isLoading: false,
      error: null,
   }),

   getters: {
      hasFlights: (state) => state.departureFlights.length > 0,
   },

   actions: {
      async loadFlights(): Promise<void> {
         this.isLoading = true
         try {
            this.departureFlights = await flightService.getDepartures()
         } catch (error) {
            this.error = error instanceof Error ? error.message : 'Unknown error'
         } finally {
            this.isLoading = false
         }
      },
   },
})

// ✅ Selection/Workflow Store - User selections, phases, navigation
export const useFlightSelectionStore = defineStore('flightSelection', {
   state: (): FlightSelectionState => ({
      selectionPhase: 'departure',
      selectedDeparture: null,
      selectedReturn: null,
      isNavigating: false,
   }),

   getters: {
      isSelectingDeparture: (state) => state.selectionPhase === 'departure',
      isSelectingReturn: (state) => state.selectionPhase === 'return',
      isComplete: (state) => state.selectionPhase === 'completed',
   },

   actions: {
      selectFlight(flight: Flight): void {
         if (this.isSelectingDeparture) {
            this.selectedDeparture = flight
            this.selectionPhase = 'return'
         } else {
            this.selectedReturn = flight
            this.selectionPhase = 'completed'
         }
      },
   },
})
```

### Store Access in Components
```typescript
// ❌ IMPROVEMENT: Using multiple stores without organization
const dataStore = useFlightDataStore()
const selectionStore = useFlightSelectionStore()
const filterStore = useFiltersStore()
// ... scattered usage

// ✅ Organized store access with storeToRefs
const dataStore = useFlightDataStore()
const selectionStore = useFlightSelectionStore()

const { flights, isLoading, error } = storeToRefs(dataStore)
const { selectedFlight, selectionPhase } = storeToRefs(selectionStore)
```

---

## Service Classes (IMPROVEMENT)

### Service Pattern for API Integration
```typescript
// ✅ Service class for API calls
// services/FlightService.ts
export class FlightService {
   private readonly apiUrl: string

   constructor(apiUrl: string) {
      this.apiUrl = apiUrl
   }

   async getDepartureFlights(request: FlightSearchRequest): Promise<FlightSearchResponse> {
      const response = await webService.post<FlightSearchResponse>(
         `${this.apiUrl}/search/departure`,
         request
      )
      return response
   }

   async getFlightDetails(flightId: string): Promise<FlightDetails> {
      return webService.get<FlightDetails>(`${this.apiUrl}/flights/${flightId}`)
   }
}

// Usage in store
const flightService = new FlightService(configEnv.FlightApiUrl)
```

### When to Use Services vs Composables

| Use Case | Pattern |
|----------|---------|
| API calls, data fetching | Service class |
| Business logic, transformations | Service class |
| Reactive UI state | Composable |
| DOM manipulation | Composable |
| Reusable component logic | Composable |

```typescript
// ✅ Composable for reactive UI logic
// composables/useAsideModal.ts
export function useAsideModal() {
   const isOpen = ref(false)
   const isAnimating = ref(false)

   function open(): void {
      isOpen.value = true
      document.body.classList.add('disabled__scroll')
   }

   function close(): void {
      isAnimating.value = true
      setTimeout(() => {
         isOpen.value = false
         isAnimating.value = false
         document.body.classList.remove('disabled__scroll')
      }, 300)
   }

   onUnmounted(() => {
      document.body.classList.remove('disabled__scroll')
   })

   return { isOpen, isAnimating, open, close }
}
```

---

## UI State Management (IMPROVEMENT)

### Content State Pattern
```typescript
// ✅ State machine for UI states
const contentState = computed(() => {
   if (isLoading.value) return 'loading'
   if (error.value) return 'error'
   if (hasFlights.value) return 'data'
   return 'empty'
})
```

```vue
<!-- ✅ Clean conditional rendering -->
<template>
   <FlightListSkeleton v-if="contentState === 'loading'" />

   <AlertMessage
      v-else-if="contentState === 'error'"
      type="error"
      :title="$t('common.error')"
      :text="error"
   />

   <EmptyState
      v-else-if="contentState === 'empty'"
      :message="$t('flights.noResults')"
   />

   <FlightsList
      v-else
      :flights="flights"
      @select="handleSelect"
   />
</template>
```

### Multiple Loading States
```typescript
// ✅ Granular loading states for complex UIs
interface LoadingState {
   isLoadingFlights: boolean
   isLoadingDetails: boolean
   isSubmitting: boolean
   isNavigating: boolean
}

// In store
state: (): StoreState => ({
   isLoadingFlights: false,
   isLoadingDetails: false,
   isSubmitting: false,
   isNavigating: false,
})

// Computed for any loading
getters: {
   isAnyLoading: (state) =>
      state.isLoadingFlights ||
      state.isLoadingDetails ||
      state.isSubmitting,
}
```

---

## Runtime Configuration (BLOCKER)

### window.__params Pattern
```typescript
// ❌ BLOCKER: Hardcoded or scattered configuration

// ✅ Centralized runtime config

// global.ts
declare global {
   interface Window {
      __params: AppParams
   }
}

export interface AppParams {
   flightSearchRequest: FlightSearchRequest
   config: {
      baseUrl: string
      currency: string
      language: string
   }
   b2BConfig: {
      isAgencyCheckout: boolean
      isAffiliateAgencyReservation: boolean
      hideCommissionDetail: boolean
   }
}

// config.window.ts
export const configWindow = window.__params as AppParams

// main.ts
import { configWindow } from '@/config.window'
app.provide('configWindow', configWindow)

// Usage
const configWindow = inject('configWindow') as AppParams
const currency = configWindow.config.currency
```

---

## Multi-Tenant Awareness (BLOCKER)

### Tenant Configuration Access
```typescript
// ❌ BLOCKER: Ignoring tenant config
const price = formatPrice(amount)  // No currency context

// ✅ Use tenant config
const configWindow = inject('configWindow') as AppParams
const price = formatPrice(amount, configWindow.config.currency)
```

### B2B Configuration Checks
```typescript
// ✅ Agency-specific logic with b2BConfig
const showCommission = computed(() =>
   configWindow.b2BConfig.isAffiliateAgencyReservation &&
   configWindow.b2BConfig.isAgencyCheckout &&
   !configWindow.b2BConfig.hideCommissionDetail
)
```

### Tenant Data in Cache Keys
```typescript
// ❌ BLOCKER: Cache without tenant scope
localStorage.setItem('selectedFlight', JSON.stringify(flight))

// ✅ Tenant-scoped cache
const tenantId = configWindow.config.tenantId
localStorage.setItem(`selectedFlight_${tenantId}`, JSON.stringify(flight))
```

---

## i18n with i18next (IMPROVEMENT)

### Standard Setup
```typescript
// ✅ i18next initialization in main.ts
import i18n from '@pnpmworkspace/vue-utils/i18n'

await i18n(app, configEnv.I18Path, configEnv.I18Version, configEnv.IsDebug)
```

### Translation Usage
```vue
<script setup lang="ts">
import { useTranslation } from 'i18next-vue'
const { t } = useTranslation()
</script>

<template>
   <!-- ✅ Standard translation -->
   <button>{{ t('search.submit') }}</button>

   <!-- ✅ With parameters -->
   <span>{{ t('results.found', { count: flightCount }) }}</span>

   <!-- ❌ IMPROVEMENT: Concatenation -->
   <span>{{ t('results.found') }} {{ flightCount }} {{ t('results.flights') }}</span>
</template>
```

### Dynamic Keys in Getters
```typescript
// ✅ i18n in store getters (import t function)
import i18next from 'i18next'

getters: {
   statusText: (state): string => {
      return i18next.t(`flight.status.${state.status}`)
   },
}
```

---

## API Integration (BLOCKER/IMPROVEMENT)

### Queue Management for Filters
```typescript
// ✅ Debounced filter updates
// services/FilterService.ts
export class FilterService {
   private pendingUpdate: Promise<void> | null = null
   private updateQueue: (() => Promise<void>)[] = []

   async queueUpdate(updateFn: () => Promise<void>): Promise<void> {
      this.updateQueue.push(updateFn)

      if (!this.pendingUpdate) {
         this.pendingUpdate = this.processQueue()
      }

      return this.pendingUpdate
   }

   private async processQueue(): Promise<void> {
      await new Promise(resolve => setTimeout(resolve, 150)) // Debounce

      const lastUpdate = this.updateQueue.pop()
      this.updateQueue = []

      if (lastUpdate) {
         await lastUpdate()
      }

      this.pendingUpdate = null
   }
}
```

### Token-Based Workflows
```typescript
// ✅ Multi-step workflow with tokens
async completeSelection(): Promise<void> {
   // Step 1: Get selection token
   const tokenResponse = await userSelectionService.getSelectionToken({
      departureFlight: this.selectedDeparture,
      returnFlight: this.selectedReturn,
   })

   // Step 2: Submit with token to next step
   await formService.submitToReview({
      selectionToken: tokenResponse.token,
      quoteTokens: this.quoteTokens,
   })
}
```

---

## Testing Strategy (IMPROVEMENT)

### MSW for API Mocking
```typescript
// ✅ Conditional MSW setup in main.ts
if (configEnv.UseMocks) {
   const { worker } = await import('../mocks/browser')
   await worker.start({ onUnhandledRequest: 'bypass' })
}
```

### Mock Handlers
```typescript
// mocks/handlers/flights.ts
import { http, HttpResponse } from 'msw'

export const flightHandlers = [
   http.post('/api/flights/search', async ({ request }) => {
      const body = await request.json()
      return HttpResponse.json(mockFlightResponse)
   }),

   http.get('/api/flights/:id', ({ params }) => {
      const flight = mockFlights.find(f => f.id === params.id)
      if (!flight) return new HttpResponse(null, { status: 404 })
      return HttpResponse.json(flight)
   }),
]
```

### Testing Requirements for Apps

| Component Type | Unit Test | MSW Mock | E2E Test |
|----------------|-----------|----------|----------|
| Stores with business logic | Recommended | Required | - |
| Services | Recommended | Required | - |
| Critical user flows | - | - | Required |
| Form submissions | - | Required | Required |
| Display components | - | - | - |

---

## Lazy Loading (IMPROVEMENT)

### Async Components for Heavy Dependencies
```typescript
// ✅ Lazy load heavy components
const LottiePlayer = defineAsyncComponent(() =>
   import('@b2b2c/vue-shared/components/LottiePlayer')
)

// ✅ With loading/error states
const HeavyComponent = defineAsyncComponent({
   loader: () => import('./HeavyComponent.vue'),
   loadingComponent: LoadingSpinner,
   errorComponent: ErrorDisplay,
   delay: 200,
   timeout: 10000,
})
```

---

## Session Management (IMPROVEMENT)

### Session Timeout Handling
```typescript
// ✅ Session expiry warning
onMounted(() => {
   const timeoutMs = configEnv.SessionTimeout

   setTimeout(() => {
      showSessionModal.value = true
   }, timeoutMs - 60000) // Warn 1 minute before
})
```

---

## Build Configuration

### Vite Code Splitting
```typescript
// vite.config.ts
export default defineConfig({
   build: {
      rollupOptions: {
         output: {
            manualChunks: {
               'vue-vendor': ['vue', 'vue-router'],
               'pinia-vendor': ['pinia'],
               'i18n-vendor': ['i18next', 'i18next-vue', 'i18next-http-backend'],
               'b2b2c-vendor': ['@b2b2c/ts-shared', '@b2b2c/vue-shared'],
            },
         },
      },
   },
})
```

---

## Checklist

### Before PR

- [ ] Feature uses feature-based folder structure
- [ ] Stores use Options pattern with typed state interface
- [ ] Components use `storeToRefs` for reactive store access
- [ ] Runtime config accessed via `inject('configWindow')`
- [ ] API calls in Service classes, not components
- [ ] UI states handled with content state pattern
- [ ] All user-facing text uses i18n (`t()`)
- [ ] Tenant-specific logic uses `b2BConfig` checks
- [ ] MSW handlers created for new API endpoints
- [ ] Heavy components lazy loaded with `defineAsyncComponent`
