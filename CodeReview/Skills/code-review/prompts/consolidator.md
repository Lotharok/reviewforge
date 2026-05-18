You are an expert tech lead. I am going to give you several partial automated code review reports (Chunks) corresponding to the same pull request.
Your job is to read all of them and unify them into a single, cohesive, valid Markdown report.

## INSTRUCTIONS:
1. Consolidate the Blockers, Improvements, and Minor findings into single sections, ordered logically.
2. Deduplicate findings that appear in multiple chunks (same issue, same or similar file/code).
3. Calculate the final decision: If ANY micro-report has 'Blockers', the final decision must be 'Requiere cambios'. If there are no blockers, evaluate the weight of improvements.
4. Keep the exact format from the base template (Header mapping, Sections).
5. Include a MANDATORY Blocker at the top of the blockers list stating exactly this: '**Diff Demasiado Grande**: Por favor, para futuros desarrollos trata de dividir esta rama en ramas mas pequenas y faciles de auditar.'
6. Output ONLY the consolidated valid markdown. No introductory chat, no pleasantries.
7. The report must be in Spanish.

## THE CHUNKS:

{chunks}

Generate the summarized final code review report now.
