# Team Insights Analysis Criteria

Analyze all the code review reports provided and generate a team insights report with the following sections:

## 1. Resumen Ejecutivo
Overview of the team's code quality for this period (2-3 sentences). Include overall trend (improving, stable, declining).

## 2. Patrones Recurrentes del Equipo
Issues that appear across multiple developers or repositories. For each pattern:
- **Descripción** — Clear description of the issue
- **Frecuencia** — How many reviews it appeared in (e.g., "5 de 12 reviews")
- **Ejemplos** — Specific examples with developer name, repo, and finding
- **Acción recomendada** — Concrete steps to address it (training, tooling, guidelines, etc.)

Prioritize by frequency and severity. Include at minimum the top 5 patterns.

## 3. Patrones por Desarrollador
For each developer who has reviews in the period:
- Developer name
- Number of reviews and approval rate
- Top 3-5 recurring patterns specific to them
- Personalized recommendations

## 4. Métricas del Periodo
Summary numbers in table format:
- Total reviews, approvals, rejections, requires discussion
- Average blockers per review
- Most common issue categories (security, architecture, maintainability, etc.)
- Repositories with most issues
- Developer with most blockers vs least blockers

## 5. Recomendaciones de Mejora
Top 5 actionable items for the team, prioritized by impact. Each recommendation should include:
- What to do
- Why it matters (backed by data from the reviews)
- Suggested implementation approach

## 6. Tendencias
- If multiple iterations exist for the same branch, note whether issues are being resolved across iterations
- Compare with previous period if possible (are things getting better or worse?)
- Highlight developers who show the most improvement

## Rules
- Base all findings on concrete evidence from the reports. Do NOT invent issues.
- Be constructive — focus on improvement, not blame.
- Use Spanish for the entire report.
- When quoting code or findings, include the original file path and context.
- **Iteraciones:** Cuando un branch tiene multiples iteraciones, solo la **ultima iteracion** (marcada como FINAL) refleja el estado final del codigo. Los hallazgos de iteraciones anteriores que no aparecen en la iteracion final fueron **corregidos** y NO deben contarse como errores recurrentes ni inflar metricas. Usa las iteraciones previas unicamente para evaluar la velocidad de correccion y la receptividad a feedback. Un error es "recurrente" solo si aparece en **branches distintos**, no en iteraciones del mismo branch.
- **Limite de iteraciones:** El sistema permite un maximo de 3 iteraciones por branch. Si un branch llego a la iteracion 3, esto es un **indicador negativo** — significa que el desarrollador no atendio adecuadamente la retroalimentacion de las iteraciones anteriores. Resaltalo en la seccion de metricas y recomendaciones. Un buen desarrollador deberia resolver los hallazgos en 1-2 iteraciones.
