# Rules for coding agents (Cursor, Claude Code)

Read `docs/SPEC.md` before any work. The other docs are binding for their area:
`docs/CONTENT-GUIDE.md` (content and licensing), `docs/RISK-METHOD.md` (risk maths),
`docs/TEST-COMPANY.md` (the one test fixture), `docs/DESIGN.md` (all UI, HTML, DOCX and XLSX look and wording),
`docs/BUILD-PLAN.md` (milestones), `docs/BACKLOG.md` (queued work after the build plan), `docs/SIMPLE-MODE.md` (phase 2: Simple/Expert modes, explanations, policy pack). The product name shown to users is **PeritumAI Policy**.

## Hard rules
1. **Offline.** No network calls at runtime or in tests. No telemetry. No LLM calls from the app.
2. **Deterministic.** Same content pack + same company file + same `--as-of` date = byte-identical output.
   Sort everything by ID with ordinal comparison. Use `CultureInfo.InvariantCulture`. No `DateTime.Now`
   in output. The date comes from `--as-of` only.
3. **Copyright.** Never put text from ISO/IEC standards, the AICPA SOC 2 criteria, or PCI DSS into any file.
   For those, store only the ID plus a fresh one-line summary of at most 25 words, in your own words and your
   own sentence structure. EU law, US federal/state law, and NIST publications may be quoted, with a citation.
4. **Every content item has `status` and `sources`.** New content is always `status: draft`. Never set
   `reviewed` or `approved`. Only the human reviewer does that.
5. **Never invent a legal reference.** If you are not sure an article, paragraph, annex point or date is right,
   add it with `verify: true` and a `verify_note`. A wrong citation is worse than a flagged one.
6. **The engine never guesses.** If a decision depends on judgment (e.g. an Art. 6(3) derogation, NIS2
   size exceptions, "public service"), output `needs_review` with the reason. Never output a confident answer.
7. **Every decision is traced.** Every classification, applicability result, selected clause and risk score
   records the rule ID and the facts it used.
8. **Tests must pass** before you say a milestone is done: `dotnet build` and `dotnet test` with zero failures,
   then `peritum validate`. Paste the summary lines.
9. **Golden files** (`tests/**/golden/`) change only when the milestone prompt says so. If a golden diff appears
   unexpectedly, stop and report it. Do not re-accept it.
10. Do not delete or rewrite content files you were not asked to touch.
11. **Official texts.** Frameworks with a folder in `content/sources/` (EU AI Act, GDPR, NIS2, DORA, NIST CSF 2.0,
    NIST AI RMF, NIST AI 600-1, CCPA, NYC LL144) quote only that text. Never type or edit a quote by hand: re-import with
    `python tools/import_sources.py`, then `python tools/sync_quotes.py`. The validator rejects any quote line that is
    not word for word in the official text. Never edit `content/sources/` by hand.
