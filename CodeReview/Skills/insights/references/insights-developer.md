# Developer Insights Analysis Criteria

Analyze all the code review reports for the specified developer and generate a personal insights report with the following sections:

## 1. Resumen
Overview of this developer's code quality trends (2-3 sentences). Be honest but constructive.

## 2. Errores Recurrentes
Issues that appear repeatedly across this developer's reviews. For each:
- **Descripción** — Clear description of the issue
- **Frecuencia** — How many reviews it appeared in
- **Ejemplos concretos** — File paths, code snippets, and findings from actual reports
- **Cómo evitarlo** — Specific, actionable guidance on how to prevent this going forward
- **Recursos** — Links to documentation or patterns that would help (if applicable)

Prioritize by frequency and severity. Include at minimum the top 5 patterns.

## 3. Fortalezas
Areas where this developer consistently does well. Back with evidence from the reports. Examples:
- Consistent proper error handling
- Good naming conventions
- Clean separation of concerns
- Effective use of design patterns

## 4. Métricas Personales
Summary numbers in table format:
- Total reviews and approval rate
- Average blockers, improvements, and minor issues per review
- Most common issue categories
- Repos reviewed
- Iteration effectiveness (do issues get fixed in subsequent iterations?)

## 5. Plan de Mejora
Top 3 concrete, actionable recommendations personalized for this developer. Each should include:
- **Qué hacer** — Specific action
- **Por qué** — Backed by evidence from their reviews
- **Cómo** — Practical steps or resources

## 6. Evolución
- Track progress across reviews: are the same mistakes repeating or being corrected?
- If multiple iterations exist for the same branch, evaluate how effectively feedback was addressed
- Highlight positive trends and areas still needing attention

## Rules
- Base all findings on concrete evidence from the reports. Do NOT invent issues.
- Be constructive and encouraging — this is a growth tool, not a punishment.
- Use Spanish for the entire report.
- When quoting code or findings, include the original file path and context.
- Address the developer directly using "tú" (informal).
- **Iteraciones:** Cuando un branch tiene multiples iteraciones, solo la **ultima iteracion** (marcada como FINAL) refleja el estado final del codigo. Los hallazgos de iteraciones anteriores que no aparecen en la iteracion final fueron **corregidos** y NO deben contarse como errores recurrentes ni inflar metricas. Usa las iteraciones previas para evaluar que tan rapido y efectivamente se corrigieron los problemas — esto es positivo. Un error es "recurrente" solo si aparece en **branches distintos**, no en iteraciones del mismo branch.
- **Limite de iteraciones:** El sistema permite un maximo de 3 iteraciones por branch. Si llegaste a la iteracion 3, es una senal de que no se esta atendiendo adecuadamente la retroalimentacion. Lo ideal es resolver los hallazgos en 1-2 iteraciones. Si esto ocurre frecuentemente, mencionalo como area de mejora prioritaria.
