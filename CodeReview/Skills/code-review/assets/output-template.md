# Code Review - {branch_name}

**Rama:** `{branch_name}`
**Base:** `{base_branch}`
**Perfil aplicado:** `{profile}`
**Fecha:** {date}

**Objetivo del cambio:** {description}

---

## Resumen Ejecutivo

| Categoria                         | Cantidad             |
| --------------------------------- | -------------------- |
| 🔴 Bloqueantes                    | {blocker_count}      |
| 🟡 Mejoras Recomendadas           | {improvement_count}  |
| 🔵 Sugerencias Menores            | {minor_count}        |
| ⚪ Reconocidos (no se corregiran) | {acknowledged_count} |
| 🟢 Aspectos Positivos             | {positive_count}     |

---

## Hallazgos

### 🔴 Bloqueantes

Estos items deben corregirse antes de aprobar el PR:

#### 1. {title}

**Archivo:** `{file_path}:{line_number}`

```{language}
// Problema
{code_snippet}
```

**Problema:** {description}

**Solucion sugerida:**

```{language}
{suggested_fix}
```

---

<!-- Repeat for each blocker -->

### 🟡 Mejoras Recomendadas

Estos items mejoran la calidad del codigo pero no son bloqueantes:

#### {n}. {title}

**Archivo:** `{file_path}:{line_number}`

```{language}
{code_snippet}
```

**Riesgo/Problema:** {description}

**Solucion sugerida:**

```{language}
{suggested_fix}
```

---

<!-- Repeat for each improvement -->

### 🔵 Sugerencias Menores

#### {n}. {title}

**Archivo:** `{file_path}:{line_number}`

{description}

---

<!-- Repeat for each minor suggestion -->

### ⚪ Hallazgos Reconocidos

<!--
Only include this section when acknowledgments.md exists and there are recognized findings.
These are findings the developer explicitly accepted (business decision, team convention, etc.).
They do NOT count toward Bloqueantes/Mejoras/Sugerencias totals.
Omit this section entirely if there are no acknowledged findings.
-->

#### {n}. ⚪ RECONOCIDO — {title}

**Archivo:** `{file_path}:{line_number}`

---

<!-- Repeat for each acknowledged finding -->

## Recordatorios Pre-Integracion

<!--
This section is for non-blocking reminders about things that are expected during development
but must be addressed before integration/release. Example: branch/pre-release package references.
Only include this section if there are reminders to show. Do NOT count these as findings.
-->

- ⚠️ {reminder_description}

---

## Decision

| Estado       | Descripcion          |
| ------------ | -------------------- |
| **{status}** | {status_description} |

<!--
Status options:
- Aprobado: Sin bloqueantes, mejoras son opcionales
- Requiere cambios: Corregir items bloqueantes antes de merge
- Requiere discusion: Decisiones arquitectonicas pendientes
-->

---

_Generado por Code Review Skill_
