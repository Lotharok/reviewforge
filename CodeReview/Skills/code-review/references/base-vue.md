# Base Vue 3 Review Criteria

Applies to ALL Vue.js 3 projects regardless of profile.

## Mandatory Standards

| Aspect | Standard |
|--------|----------|
| **Components** | `<script setup lang="ts">` (Composition API) |
| **State Management** | Pinia with Options Stores |
| **Language** | TypeScript strict mode |
| **Formatting** | Prettier (tabWidth: 3, printWidth: 120) |
| **Linting** | ESLint 9+ flat config |
| **Import Order** | Enforced by simple-import-sort |

---

## Security (BLOCKER)

### XSS via v-html
```vue
<!-- ❌ BLOCKER: Unsanitized user input -->
<div v-html="userProvidedContent"></div>

<!-- ✅ Sanitize or avoid v-html -->
<div v-html="sanitizedContent"></div>

<script setup lang="ts">
import DOMPurify from 'dompurify'
const sanitizedContent = computed(() => DOMPurify.sanitize(userProvidedContent.value))
</script>
```

### Secrets in Client Code
```typescript
// ❌ BLOCKER: API keys in frontend
const API_KEY = 'sk-1234567890'
const response = await fetch(url, { headers: { 'X-API-Key': API_KEY } })

// ✅ Use backend proxy for sensitive APIs
const response = await fetch('/api/proxy/external-service')
```

### eval() and Dynamic Code
```typescript
// ❌ BLOCKER: Dynamic code execution
eval(userInput)
new Function(userInput)()

// ✅ Never execute user-provided code
```

---

## Reactivity (BLOCKER)

### Losing Reactivity with Props
```typescript
// ❌ BLOCKER: Destructuring loses reactivity
const { count, name } = props  // Not reactive!
watch(count, () => {})  // Won't work

// ✅ Use toRefs or access directly
const { count, name } = toRefs(props)
// or
watch(() => props.count, () => {})
```

### Losing Reactivity with Stores
```typescript
// ❌ BLOCKER: Destructuring store loses reactivity
const store = useFlightStore()
const { isLoading, flights } = store  // Not reactive!

// ✅ Use storeToRefs for reactive destructuring
import { storeToRefs } from 'pinia'
const store = useFlightStore()
const { isLoading, flights } = storeToRefs(store)
```

### Mutating Props
```vue
<!-- ❌ BLOCKER: Mutating props directly -->
<script setup lang="ts">
const props = defineProps<{ modelValue: string }>()
props.modelValue = 'new value'  // WRONG
</script>

<!-- ✅ Emit events -->
<script setup lang="ts">
const props = defineProps<{ modelValue: string }>()
const emit = defineEmits<{ 'update:modelValue': [value: string] }>()
emit('update:modelValue', 'new value')
</script>
```

### Reactive Object Replacement
```typescript
// ❌ BLOCKER: Replacing reactive object loses reactivity
let state = reactive({ count: 0 })
state = reactive({ count: 1 })  // Original watchers broken

// ✅ Mutate properties instead
const state = reactive({ count: 0 })
state.count = 1

// Or use ref for replaceable values
const state = ref({ count: 0 })
state.value = { count: 1 }
```

---

## Pinia State Management (BLOCKER/IMPROVEMENT)

### Store Structure (Options Stores)
```typescript
// ✅ Standard store structure
import { defineStore } from 'pinia'

interface StoreState {
   flights: Flight[]
   isLoading: boolean
   error: string | null
}

export const useFlightStore = defineStore('flights', {
   state: (): StoreState => ({
      flights: [],
      isLoading: false,
      error: null,
   }),

   getters: {
      hasFlights: (state): boolean => state.flights.length > 0,

      flightCount: (state): number => state.flights.length,
   },

   actions: {
      async fetchFlights(): Promise<void> {
         this.isLoading = true
         this.error = null
         try {
            this.flights = await flightService.getFlights()
         } catch (error) {
            this.error = error instanceof Error ? error.message : 'Unknown error'
         } finally {
            this.isLoading = false
         }
      },

      clearFlights(): void {
         this.flights = []
         this.error = null
      },
   },
})
```

### Direct Store Mutation Outside Actions
```typescript
// ❌ BLOCKER: Mutating store state directly from component
const store = useFlightStore()
store.flights = []  // Direct mutation
store.$state.isLoading = true  // Direct mutation

// ✅ Use actions
store.clearFlights()
store.fetchFlights()
```

### Untyped Store State
```typescript
// ❌ IMPROVEMENT: No interface for state
export const useFlightStore = defineStore('flights', {
   state: () => ({
      flights: [],  // Type is never[]
      isLoading: false,
   }),
})

// ✅ Typed state interface
interface FlightState {
   flights: Flight[]
   isLoading: boolean
}

export const useFlightStore = defineStore('flights', {
   state: (): FlightState => ({
      flights: [],
      isLoading: false,
   }),
})
```

---

## Configuration (BLOCKER)

### Runtime Configuration via window.__params
```typescript
// ✅ Standard pattern for runtime config from server

// types/global.ts
declare global {
   interface Window {
      __params: AppParams
   }
}

// config.window.ts
export const configWindow = window.__params as AppParams

// main.ts
app.provide('configWindow', configWindow)

// Component/Store usage
const configWindow = inject('configWindow') as AppParams
```

### Build-time Configuration
```typescript
// ✅ Standard pattern for build-time config

// config.env.ts
export const configEnv = {
   UseMocks: import.meta.env.VITE_USE_MOCKS === 'true',
   IsDebug: import.meta.env.VITE_IS_DEBUG === 'true',
   I18Path: import.meta.env.VITE_I18_PATH,
   I18Version: import.meta.env.VITE_I18_VERSION || '1',
   ApiUrl: import.meta.env.VITE_API_URL,
}

// main.ts
app.provide('configEnv', configEnv)
```

### Hardcoded Configuration
```typescript
// ❌ BLOCKER: Hardcoded values
const API_URL = 'https://api.production.com'
const TIMEOUT = 30000

// ✅ Use configuration objects
const configEnv = inject('configEnv') as ConfigEnv
const apiUrl = configEnv.ApiUrl
```

---

## Performance (BLOCKER/IMPROVEMENT)

### Missing Keys in v-for
```vue
<!-- ❌ BLOCKER: No key or index as key -->
<div v-for="item in items">{{ item.name }}</div>
<div v-for="(item, index) in items" :key="index">{{ item.name }}</div>

<!-- ✅ Unique stable key -->
<div v-for="item in items" :key="item.id">{{ item.name }}</div>
```

### Expensive Computations in Template
```vue
<!-- ❌ IMPROVEMENT: Complex logic in template (re-runs every render) -->
<div>{{ items.filter(i => i.active).sort((a,b) => a.date - b.date).map(i => i.name).join(', ') }}</div>

<!-- ✅ Use computed -->
<div>{{ activeItemNames }}</div>

<script setup lang="ts">
const activeItemNames = computed(() =>
   items.value
      .filter(i => i.active)
      .sort((a, b) => a.date - b.date)
      .map(i => i.name)
      .join(', ')
)
</script>
```

### v-if with v-for
```vue
<!-- ❌ IMPROVEMENT: v-if on same element as v-for -->
<div v-for="item in items" v-if="item.active" :key="item.id">

<!-- ✅ Filter in computed or use template wrapper -->
<div v-for="item in activeItems" :key="item.id">

<!-- or -->
<template v-for="item in items" :key="item.id">
   <div v-if="item.active">
</template>
```

---

## Memory Leaks (BLOCKER)

### Uncleared Event Listeners
```typescript
// ❌ BLOCKER: Event listener never removed
onMounted(() => {
   window.addEventListener('resize', handleResize)
})

// ✅ Cleanup in onUnmounted
onMounted(() => {
   window.addEventListener('resize', handleResize)
})
onUnmounted(() => {
   window.removeEventListener('resize', handleResize)
})
```

### Uncleared Intervals/Timeouts
```typescript
// ❌ BLOCKER: Interval never cleared
onMounted(() => {
   setInterval(pollData, 5000)
})

// ✅ Store and clear reference
let intervalId: number
onMounted(() => {
   intervalId = setInterval(pollData, 5000)
})
onUnmounted(() => {
   clearInterval(intervalId)
})
```

### Blob URLs Not Revoked
```typescript
// ❌ BLOCKER: Blob URL memory leak
const blobUrl = URL.createObjectURL(blob)
// Never revoked

// ✅ Revoke on cleanup
const blobUrl = ref<string | null>(null)

onMounted(() => {
   blobUrl.value = URL.createObjectURL(blob)
})

onUnmounted(() => {
   if (blobUrl.value) {
      URL.revokeObjectURL(blobUrl.value)
   }
})
```

---

## Error Handling (IMPROVEMENT)

### Unhandled Async Errors
```typescript
// ❌ IMPROVEMENT: No error handling
async function fetchUser() {
   const user = await api.getUser()  // If fails, error lost
   userData.value = user
}

// ✅ Handle errors with typed error state
async function fetchUser(): Promise<void> {
   try {
      userData.value = await api.getUser()
   } catch (error) {
      errorMessage.value = error instanceof Error ? error.message : 'Unknown error'
      console.error('fetchUser failed:', error)
   }
}
```

### Missing Loading/Error States
```vue
<!-- ❌ IMPROVEMENT: No loading/error states -->
<div>{{ userData.name }}</div>

<!-- ✅ Handle all states -->
<div v-if="isLoading">Loading...</div>
<div v-else-if="error">{{ error }}</div>
<div v-else>{{ userData.name }}</div>
```

---

## TypeScript (IMPROVEMENT/MINOR)

### Missing Type Definitions on Props/Emits
```typescript
// ❌ IMPROVEMENT: No types on props/emits
const props = defineProps(['title', 'count'])
const emit = defineEmits(['update', 'delete'])

// ✅ Typed props and emits
interface Props {
   title: string
   count: number
}
const props = defineProps<Props>()

const emit = defineEmits<{
   update: [value: string]
   delete: [id: number]
}>()
```

### Using `any` Type
```typescript
// ❌ MINOR: Using any
const data: any = await fetchData()

// ✅ Proper types
interface UserData { id: number; name: string }
const data: UserData = await fetchData()
```

---

## Naming Conventions (MINOR)

| Element | Convention | Example |
|---------|------------|---------|
| Components | PascalCase | `FlightCard.vue` |
| Composables | camelCase with `use` prefix | `useFlightSearch.ts` |
| Services | PascalCase with `Service` suffix | `FlightService.ts` |
| Stores (Pinia) | camelCase with `use` + `Store` | `useFlightStore` |
| Props | camelCase | `flightData` |
| Events | kebab-case | `@update-flight` |
| CSS classes | kebab-case or BEM | `flight-card__header` |
| Interfaces | PascalCase | `FlightSearchRequest` |
| Types | PascalCase | `FlightStatus` |

---

## Props and Attributes in Templates (IMPROVEMENT)

### Props Naming Convention
```vue
<!-- ❌ IMPROVEMENT: camelCase props in template -->
<TextInput :errorMessage="errors.name" :typePassenger="ageRange" />

<!-- ✅ kebab-case props in template (Vue auto-converts to camelCase) -->
<TextInput :error-message="errors.name" :type-passenger="ageRange" />
```

### Custom Attributes on Native HTML Elements
```vue
<!-- ❌ IMPROVEMENT: Custom non-standard attribute on native element -->
<input :typePassenger="typePassenger" />
<select :typePassenger="typePassenger" />

<!-- ✅ Use data-* attributes for custom data on native elements -->
<input :data-type-passenger="typePassenger" />
<select :data-type-passenger="typePassenger" />
```

HTML attributes are case-insensitive, so `:typePassenger` renders as `typepassenger` in the DOM. Using `data-*` attributes is the standard way to attach custom data to native elements.

### Duplicate or Non-Existent Props
```vue
<!-- ❌ IMPROVEMENT: Duplicate prop with wrong casing (max-length maps to maxLength, not maxlength) -->
<TextInput :max-length="10" :maxlength="10" />

<!-- ✅ Use the correct prop name only -->
<TextInput :maxlength="10" />
```

When a prop is defined as `maxlength` (all lowercase), the kebab-case equivalent is also `maxlength`, NOT `max-length`. The kebab conversion only applies to camelCase boundaries (e.g., `errorMessage` → `error-message`).

---

## Import Organization (MINOR)

Enforced by `simple-import-sort`. Order:

```typescript
// 1. Node.js built-ins
import { fileURLToPath } from 'node:url'

// 2. External dependencies
import { storeToRefs } from 'pinia'
import { computed, onMounted, ref } from 'vue'

// 3. Workspace packages
import type { FlightSearch } from '@pnpmworkspace/types'
import { AlertMessage } from '@b2b2c/vue-shared/components'

// 4. Internal aliases (@/)
import { configEnv } from '@/config.env'
import FlightCard from '@/components/FlightCard.vue'

// 5. Relative imports
import { formatPrice } from './utils'
```

---

## Component Structure (MINOR)

```vue
<!-- ✅ Recommended order -->
<script setup lang="ts">
// 1. Imports (organized by simple-import-sort)
import { storeToRefs } from 'pinia'
import { computed, onMounted } from 'vue'

import type { Flight } from '@pnpmworkspace/types'

import { useFlightStore } from '@/stores/flightStore'

// 2. Props & Emits
const props = defineProps<{ flight: Flight }>()
const emit = defineEmits<{ select: [flight: Flight] }>()

// 3. Store access with storeToRefs
const flightStore = useFlightStore()
const { isLoading, error } = storeToRefs(flightStore)

// 4. Injected config
const configWindow = inject('configWindow') as AppParams

// 5. Local reactive state
const isExpanded = ref(false)

// 6. Computed properties
const formattedPrice = computed(() =>
   `${props.flight.price} ${configWindow.config.currency}`
)

// 7. Watchers
watch(() => props.flight, (newFlight) => { /* ... */ })

// 8. Lifecycle hooks
onMounted(async () => {
   await flightStore.initialize()
})

// 9. Methods
function handleSelect(): void {
   emit('select', props.flight)
}
</script>

<template>
   <!-- Template -->
</template>

<style scoped>
/* Scoped styles */
</style>
```

---

## Forbidden Patterns (BLOCKER)

### Options API in Components
```vue
<!-- ❌ BLOCKER: Options API -->
<script>
export default {
   data() { return { count: 0 } },
   methods: { increment() { this.count++ } }
}
</script>

<!-- ✅ Composition API with script setup -->
<script setup lang="ts">
const count = ref(0)
function increment() { count.value++ }
</script>
```

### defineComponent in Applications
```typescript
// ❌ BLOCKER: defineComponent in app components (use in libraries only if needed)
import { defineComponent } from 'vue'
export default defineComponent({
   props: { title: String },
   setup(props) { /* ... */ }
})

// ✅ script setup
<script setup lang="ts">
const props = defineProps<{ title: string }>()
</script>
```
