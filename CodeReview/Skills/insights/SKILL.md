---
name: insights
description: "Generate code review insights and feedback reports. Analyzes completed code review reports to identify recurring patterns, common mistakes, and improvement opportunities. Supports team-wide and per-developer analysis."
allowed-tools: Read, Glob, Grep
---

# Code Review Insights Skill

## Workflow

1. **Determine scope** - Team-wide or per-developer analysis
2. **Gather data** - Collect completed review reports from the specified period
3. **Load reference files** - Read the appropriate template:
   - Team analysis: `./references/insights-team.md`
   - Developer analysis: `./references/insights-developer.md`
4. **Analyze patterns** - Identify recurring issues across reports
5. **Generate report** - Use the template from `./assets/output-template.md`

## Reference Files Structure

```
insights/
├── SKILL.md (this file)
├── assets/
│   └── output-template.md        # Insights report template
└── references/
    ├── insights-team.md           # Team analysis criteria
    └── insights-developer.md      # Developer analysis criteria
```

## Example Invocations

```
/insights generate team insights for the last month
/insights analyze developer juan@empresa.com reviews from 2026-01-01
```
