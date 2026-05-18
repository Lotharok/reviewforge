You are performing an automated code review. Follow these instructions precisely.

---

## INSTRUCTIONS

1. Analyze EVERY file in the diff against the criteria above.
2. For each finding, include: file path, approximate line number, code snippet, problem, and suggested fix.
3. Do NOT ask clarifying questions. Generate the report directly.
4. Fill in the template fields:
   - Branch: `{branch}`
   - Base: `{baseBranch}`
   - Profile: `{profile}`
   - Date: `{date}`
5. The report must be in Spanish (same language as the template).
6. Include ONLY findings that are clearly evidenced in the diff. Do not invent issues.
7. **Workflow context — branch packages are expected:** This code review happens BEFORE QA and BEFORE integration. It is normal and expected for `.csproj` files to reference pre-release or branch-specific NuGet packages (e.g., versions containing `-branch`, `-feature`, `-dev`, `-rc`, or similar suffixes). Do NOT flag these as blockers or findings. Instead, if you detect branch/pre-release package references, include them ONLY in the "Recordatorios Pre-Integracion" section of the template as a friendly reminder to update them before integration.
