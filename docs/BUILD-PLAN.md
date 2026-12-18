# Build plan: 2-day Cursor sprint

Full scope from day one. The engine is built in sequence. After M1 is committed, content runs in parallel chats, because
content milestones only touch `content/` (+ count checks in Content.Tests) and engine milestones only touch `src/` and `tests/`.

## How to run each milestone in Cursor
1. **New Agent chat per milestone.** Paste the prompt. `AGENTS.md` is picked up automatically, and the prompt names the docs.
2. Use your strongest model for **M1, M2, M5b, M5c, M7 and M9**. Those are logic and legal mapping. Content-volume milestones can use a cheaper one.
3. When it says it's done: run `dotnet test` and `dotnet run --project src/Peritum.Policy.Cli -- validate` yourself.
4. Commit: `git add -A` then `git commit -m "M<n>: <title>"`. One commit per milestone gives you a rollback point.
5. If the chat runs out mid-milestone, open a new chat with: *"Continue milestone M<n> from docs/BUILD-PLAN.md.
   Run `git status` and `dotnet test` first, then finish only what is missing."*

## Timeline
| When | Engine track (sequential) | Content track (parallel chats) |
|---|---|---|
| Day 1 AM | M0 scaffold (done by Claude Code) → M1 core | (wait: content needs M1's loader and test project) |
| Day 1 mid | M2 EU AI Act classifier + test company + template | M3a NIST AI RMF + AI 600-1 + OECD · M3b ISO 42001 + 23894 + 27001 |
| Day 1 PM | M4 applicability engine | M4a CSF 2.0 + SOC 2 · M4b GDPR, NIS2, DORA, CO, NYC, CCPA |
| Day 1 late | M5a controls + gap engine | |
| Day 2 AM | M5b/M5c mappings | M6a policies (AI) · M6b policies (security/privacy) |
| Day 2 mid | M6 assembly engine · M7 risk engine + catalogue | |
| Day 2 PM | M8 outputs (JSON/MD/HTML/DOCX/XLSX) | |
| Day 2 late | M9 CLI tools + test hardening · M11 self-audit | M10 desktop app (DESIGN.md) |

**If Cursor credits run out:** every engine milestone (M1, M2, M4, M5a, M6, M7, M8, M9) must land. Content gaps can be filled
later in Claude Code, because the validator and the counts show exactly what is missing.

---

## Prompts

### M1: Core model, condition DSL, facts registry, loader, validator
```
Read AGENTS.md and docs/SPEC.md (sections 3, 4, 8, 9).
Implement in Peritum.Policy.Core and Peritum.Policy.Content:
- C# records for every schema in SPEC §4 (company, framework, requirement, control, mapping, policy/section/clause, risk, evidence, raci, pack).
- Condition DSL (SPEC §4.1): YAML → AST → evaluator returning {result, factsUsed}. Your own code, no expression libraries.
- Fact registry loader (content/facts.yaml) and fact resolution for org.* and system.* paths, incl. list facts for `contains`.
- YAML loader for the whole content/ tree and for companies/*.yaml (YamlDotNet, underscore naming).
- Validator implementing every rule in SPEC §8 that does not need content yet; structured errors with file + id + message.
- Pack hashing (SPEC §9).
- CLI commands: validate, stats (Spectre.Console.Cli).
- Seed content/facts.yaml and content/vocab.yaml with every fact and vocabulary used in SPEC §4.2.
Tests (Core.Tests): every operator, every combinator, nested combinators, missing fact → error, list contains,
factsUsed correctness, pack hash stable across line endings. Content.Tests: validator runs over content/ with zero errors.
Done = dotnet build + dotnet test green, `validate` exits 0. Paste the summaries.
```

### M2: EU AI Act classifier + test company + template
```
Read AGENTS.md, docs/SPEC.md §5.1, docs/TEST-COMPANY.md, docs/CONTENT-GUIDE.md §3, and ../eu-ai-act/act-reference-data.md.
1. content/frameworks/euaia/: framework.yaml, requirements.yaml (obligation-bearing articles listed in CONTENT-GUIDE §1;
   quote the official text, cite EUR-Lex), timeline.yaml (application dates per timeline_group, every date verify: true,
   proposed_change field for the Digital Omnibus where relevant, verify: true).
2. content/rules/euaia-classification.yaml + derived-facts.yaml: rules for the 8 steps of SPEC §5.1, each with an id.
3. Classifier in Core: runs the rules in order, outputs tier/transparency/gpai/role/confidence/reasons, writes TraceEntries.
   Prohibited overrides high. Annex III + profiling = always high. Derogation without profiling = needs_review.
4. Write companies/c00-testbed.yaml exactly as described in docs/TEST-COMPANY.md, and companies/_template.yaml
   (every field from SPEC §4.2, each with a comment listing allowed values; `validate` must accept the template).
5. Golden.Tests: assert the BOLD classification findings in TEST-COMPANY.md (explicit asserts, not snapshots), plus
   that every (R) item yields needs_review.
Do not change docs/TEST-COMPANY.md. If a rule in it seems legally wrong, list it at the end of your reply instead.
```

### M3a (content): NIST AI RMF, NIST AI 600-1, OECD
```
Read AGENTS.md and docs/CONTENT-GUIDE.md. Create content/frameworks/nist-ai-rmf (all 72 subcategories, quoting NIST
text is allowed, ids like nist-ai-rmf:GOVERN-1.1), nist-ai-600-1 (the 12 GAI risks with ids such as
nist-ai-600-1:confabulation, plus their descriptions), oecd-ai (10 items, summaries only). Set framework.yaml expected_count
and complete: true. All status: draft. Add count checks to Content.Tests. Only touch content/ and Content.Tests.
```

### M3b (content): ISO 42001, ISO 23894, ISO 27001
```
Read AGENTS.md (rule 3 especially) and docs/CONTENT-GUIDE.md. These are copyrighted. Store ONLY id, ref, a short
title in your own words, and a summary of at most 25 words in your own words and structure. No `text` field.
iso42001: clauses 4–10 (sub-clause level) + Annex A (38 controls, A.2–A.10). iso23894: clause level.
iso27001: clauses 4–10 + Annex A (93 controls, themes 5–8). licence: proprietary. Count checks in Content.Tests.
Only touch content/ and Content.Tests.
```

### M4: Applicability engine
```
Read AGENTS.md, docs/SPEC.md §5, docs/TEST-COMPANY.md. Create content/rules/applicability.yaml: one rule set per
framework id in CONTENT-GUIDE §1 → mandatory | voluntary | not_applicable | needs_review, each with a reason text.
Laws: by facts (EU nexus, establishment, sector, size, financial_entity_type, markets, data subjects, thresholds as data).
Standards: voluntary when listed in profile.voluntary_frameworks, otherwise not_applicable ("not selected").
NIS2 size/sector + national transposition → needs_review where SPEC says so. DORA for financial entities.
Engine: applicability step + requirement selection (frameworks × role × tier × timeline vs --as-of → in_force | upcoming).
Extend Golden.Tests with the bold applicability and requirement findings in TEST-COMPANY.md.
Frameworks whose content does not exist yet must still resolve applicability (the requirement list is just empty).
```

### M4a (content): NIST CSF 2.0 + SOC 2
```
Read AGENTS.md and CONTENT-GUIDE. nist-csf-2: all 106 subcategories (public domain, quote allowed), ids like
nist-csf-2:GV.OC-01. soc2: proprietary, ids + own-words summary ≤25 words only: CC1–CC9 and the A, C, PI, P series.
Count checks. Only touch content/ and Content.Tests.
```

### M4b (content): GDPR, NIS2, DORA, Colorado AI Act, NYC LL144, CCPA
```
Read AGENTS.md and CONTENT-GUIDE §1 and §3. Create the requirement catalogues listed there, quoting official text with
citations. Every date, threshold and amended provision gets verify: true with a verify_note naming what to check.
Only touch content/ and Content.Tests.
```

### M5a: Control library + gap engine
```
Read AGENTS.md, SPEC §4.4, §5, CONTENT-GUIDE §4–5. Write 130–160 PAI-* controls across all domains, each with
objective, type, applies_when, test_procedure and evidence ids. Write content/evidence.yaml and content/raci.yaml
(role keys from the company files' profile.roles). Gap engine: control status from the company → per-requirement
coverage (full mapping + implemented = met, partial anywhere = partial, else gap) → per-framework coverage %.
Unit tests for the coverage maths.
```

### M5b: Mappings, AI frameworks
```
Read AGENTS.md, CONTENT-GUIDE §2. Write content/mappings for euaia, nist-ai-rmf, nist-ai-600-1, iso42001, iso23894,
oecd-ai. Every requirement mapped to ≥1 control with coverage + rationale. Use NIST's official crosswalks as the source where
they exist and cite them. Otherwise source: peritum-analysis. If a requirement has no fitting control, ADD a control
(follow M5a's format) rather than forcing a bad mapping, and list the added controls in your reply.
M5b runs in parallel with M5c: number any new control 20–39 within its domain (e.g. PAI-GOV-20) so IDs never collide.
When every requirement of a framework is mapped, set `complete: true` in its framework.yaml (M3 left it false on purpose).
```

### M5c: Mappings, security, privacy, US laws
```
Same as M5b for iso27001, nist-csf-2, soc2, gdpr, nis2, dora, co-aia, nyc-ll144, ccpa. Set `complete: true` the same way. New controls are numbered 40–59 within their domain (M5b uses 20–39). Use CSF 2.0 informative
references where relevant and cite them.
```

### M6a / M6b (content): Policies
```
Read AGENTS.md, SPEC §4.6, CONTENT-GUIDE §5–6. Write the policies listed in CONTENT-GUIDE §5:
M6a = all POL-AI-*, M6b = POL-SEC-*, POL-PRV-*, POL-RES-*. 15–30 clauses each, conditional where the guide says,
every clause has implements + sources, restricted Markdown, variables from the registry only. Each policy ends with
roles, exceptions, enforcement, review and document-control sections.
Only reference controls that exist in content/controls/. Do not create controls; if one is missing, list it in your reply.
M6a and M6b run in parallel: M6a writes only content/policies/POL-AI-*, M6b only the other policy files.
```

### M6: Policy assembly engine
```
Read SPEC §4.6 and §5. Implement assembly: policy/section/clause conditions, variable resolution, the Markdown-subset
parser (Markdig AST) with validation, and assembled-document records with per-clause trace. Tests: conditional clause
in/out, unknown variable fails validation, disallowed Markdown fails validation.
```

### M7: Risk engine + catalogue
```
Read docs/RISK-METHOD.md fully. Write content/risks/scales.yaml and 70–90 scenarios across all categories (org + system level),
each linked to controls and framework references. Implement the scoring, appetite, prohibited override and treatment
proposal exactly as specified, plus reviewer overrides (RISK-METHOD §5: effective score, reviewer-added risks, disagreements,
RSK-LEGAL-00 protection, validation). Implement every unit-test case in RISK-METHOD §7. Add the two fixture overrides to
companies/c00-testbed.yaml and companies/_template.yaml (commented example), choose the risk IDs, and record them in
docs/TEST-COMPANY.md (this is the only allowed edit to that file). Golden: the bold risk findings in TEST-COMPANY.md.
```

### M8: Outputs
```
Read SPEC §6–7 and docs/DESIGN.md (§2, §3, §7, §8). Implement run.json, trace.json, policies/*.md, policies/*.docx (OpenXML: headings, paragraphs, lists,
document-control table, header with company name, footer with disclaimer + pack version/hash + as-of), registers.xlsx
(all sheets in SPEC §6, with frozen headers, autofilter and conditional fill for risk bands), and the static HTML study
report with every page in SPEC §6.1 (Scriban templates, one CSS file, vanilla JS for filters/search/crosswalk, works from file://,
light + dark), styled per DESIGN §7 using docs/design/mockup.html as the visual reference. Add the forbidden-words test (DESIGN §3). Status badges on every clause/mapping/requirement. CLI: run, run-all (with index.html).
Snapshot tests (Verify) on run.json + policies/*.md for c00-testbed, plus the bold output and policy findings in TEST-COMPANY.md. Accept the snapshots in this milestone only.
```

### M9: Tooling + test hardening
```
Implement CLI explain, review-queue, crosswalk, pack (SPEC §7). Then go through docs/TEST-COMPANY.md item by item: every
bold item has an explicit assertion, every (R) item yields needs_review and appears on the Review checklist page.
Add tests that each validator rule rejects a deliberately broken company file and content item.
Report any expected finding the engine cannot produce and why. Do not weaken tests to make them pass.
```

### M10: Desktop app (PeritumAI Policy)
```
Read docs/DESIGN.md fully and open docs/design/mockup.html. Add Peritum.Policy.App (WPF, net10.0-windows) with the same
structure as ../Peritum Protect/peritum-protect/src/Peritum.Protect.App. Copy Protect's Themes/ folder unchanged.
Build every screen in DESIGN §5 (start with Companies, Company editor, Overview, AI systems, Risks, Review; then the rest),
the wording rules in §3, chips in §2, accessibility in §9, and the contrast + forbidden-words tests. No logic in the UI:
call Core only. Window title and wordmark: "PeritumAI Policy". Icon: docs/design/icon.svg and icon-small.svg (DESIGN §6).
```

### M11: Self-audit
```
Known issues from the M8 review, fix these first:
1. DOCX has no styles part: add word/styles.xml with real Heading 1-3, Title and Normal styles (Calibri, DESIGN §8) and use them,
   so Word's navigation pane and table of contents work.
2. DOCX prints clause ID, Draft, Implements and Sources under every clause. Keep that as the default "study" edition, and add
   `--edition clean` (CLI) that renders only the policy text, document-control table, header and footer, for client use.
3. Risk calibration: 89 of 92 risks on c00-testbed are above appetite and 46 get no reduction, because every scenario lists
   only 2 mitigations. Give each scenario 3-5 mitigations from the existing controls (status stays draft). Remove duplicates
   of RSK-LEGAL-00 (e.g. a separate emotion-recognition-at-work scenario) since the prohibited row already covers it.
   Re-accept the snapshot and update the RSK-FAIR-01 numbers in TEST-COMPANY.md and RiskGoldenTests if they change.
4. Wording (DESIGN §3): voluntary frameworks say "Chosen: listed in the company's voluntary frameworks.", not "Applies because
   Listed in profile.voluntary_frameworks." Lowercase the first word after "because". Never show raw fact paths to users.
Then continue below.
Act as a sceptical GRC auditor. Run `run companies/c00-testbed.yaml`. Read out/c00-testbed/index.html and the DOCX/XLSX
content and compare them to docs/TEST-COMPANY.md and SPEC. List: wrong classifications, missing obligations, policies or clauses
that appear but should not (e.g. GPAI or FRIA text), risks whose scores look implausible, citations that look wrong,
broken links in the report. Fix engine bugs. For content doubts, set verify: true with a
note. Do not silently change legal content.
```

---

# Phase 2: Simple mode, explanations, printable pack (docs/SIMPLE-MODE.md)

Same routine as phase 1: one chat per milestone, check with `dotnet test` and `validate`, then Claude Code reviews and commits.
Parallel chats only touch the folders their prompt names.

| Round | Chat A | Chat B |
|---|---|---|
| 1 | **S1** policy pack outputs (Render, Core model, CLI, tests) | **S2** app shell: mode switch + explanations button (App only) |
| 2 | **S3** Simple-mode questions wizard (App only) | **S4** plain-tone clause text + glossary (content + glossary loader) |
| 3 | **S5** wire-up and audit (everything) | |

### S1: Policy pack outputs
```
Read AGENTS.md, docs/SIMPLE-MODE.md (§1, §5, §6, §7) and docs/DESIGN.md §8. Work only in src/Peritum.Policy.Core (model/validator
changes for `plain`), src/Peritum.Policy.Content (validator), src/Peritum.Policy.Render, src/Peritum.Policy.Cli and tests/ (not App).
1. Add the optional clause field `plain` (SIMPLE-MODE §6) to the model and validator: same Markdown subset, no variable that
   `text` does not use. Assembly gets a "plain" option that uses `plain` when present, else `text`.
2. Add a PackWriter in Render that writes the main pack of SIMPLE-MODE §5 (files 00–07) plus `Details for specialists\` with
   today's output. Folder name: "<Company name> – AI policy pack – <as-of>", with illegal path characters removed.
   Every document follows §5's header/footer/heading-style rules. Tables in 03 and 04 have at most 5 columns in portrait.
   06 is one control per page with a TOC. 01 combines the applicable POL-AI-* clauses (plain option) into one document with a
   sign-off block and a glossary section (empty until S4 adds content/glossary.yaml; read it if present).
3. Explanations: PackWriter takes `explanations: bool`. On = study edition details and "Why this applies to you" boxes;
   off = clean (SIMPLE-MODE §3).
4. XLSX print settings (§5) for registers.xlsx.
5. CLI: `peritum run ... --pack` writes the pack layout, `--no-explanations` sets explanations off. Default stays today's layout.
6. Tests: the pack for c00-testbed and companies/calisi-hotel.yaml has every §5 file; heading styles present; table column
   counts; explanations on/off difference; XLSX page setup. Golden snapshots may change in this milestone only; report the diff.
```

### S2: App shell (mode switch, explanations button)
```
Read AGENTS.md, docs/SIMPLE-MODE.md (§1, §2, §3, §7) and docs/DESIGN.md. Work only in src/Peritum.Policy.App and
tests/Peritum.Policy.App.Tests.
1. Settings: `mode` (simple|expert, default simple for a new settings file, expert for an existing one so the owner's
   install does not change under him) and `explanations` (default true). Mirror both in Settings › Appearance.
2. The Simple | Expert segmented switch at the top of the sidebar, visible when collapsed; the Simple sidebar of §2. In Simple
   mode, add a "Questions" nav item that shows a placeholder card "The guided questions arrive in the next update. Use Expert
   mode to edit the company." (S3 replaces it.)
3. The "Show explanations / Hide explanations" toggle in the page header. Hide every why/reason/help/trace element when off,
   on every page (AI systems reasons and Why?, framework reasons, risk modifiers/mitigations, editor help text, Overview hints).
4. Run passes the explanations setting to the outputs (edition study/clean today; S5 switches it to the pack writer).
5. Tests: switching Simple <-> Expert works instantly from every page, repeatedly, without restart; the switch and toggle are
   visible on every page in both themes (extend VisualContrastTests); Simple mode hides the
   §2 items; with explanations off no reason text is visible on the AI systems, Frameworks and Risks pages; settings round-trip.
```

### S3: Questions wizard (Simple mode)
```
Read AGENTS.md and docs/SIMPLE-MODE.md §4. Work only in src/Peritum.Policy.App and tests/Peritum.Policy.App.Tests.
Replace S2's placeholder with the wizard of §4: one topic per screen, a progress bar, Back/Next, "Save and continue later",
"I don't know" where allowed, per-tool screens 7–10 repeated for each tool, a final summary with Edit links, and
"Create my policy pack" which saves and runs. It reads and writes the same company YAML as the Expert editor (use
CompanyDraft/CompanyYaml; no second file format). With explanations on, show the help text under each question.
Tests: answer the wizard for a fictional bakery with one customer chatbot; the saved file validates, ReadyToRun is empty,
and Run succeeds. Opening Calisi Hotel in the wizard shows its existing answers.
```

### S4: Plain-tone clauses and glossary (content)
```
Read AGENTS.md (rules 3, 4, 11), docs/SIMPLE-MODE.md §6 and docs/CONTENT-GUIDE.md §6. Work only in content/ (policies,
new glossary.yaml), the glossary loader in src/Peritum.Policy.Content, and tests/Peritum.Policy.Content.Tests.
1. Add `plain:` to every clause of the POL-AI-* policies: the same rule, less formal (SIMPLE-MODE §6 style), same variables.
   Keep GRC terms. Do not change `text`, ids, conditions, implements or sources. status stays draft.
2. content/glossary.yaml with the §6 terms: term, a plain definition of one sentence, source (cite the law/framework where
   the definition comes from; for ISO/SOC 2 your own words only). Load it into ContentPack, validate it (unique terms, non-empty).
3. Tests: every POL-AI-* clause has `plain`; `plain` passes the validator; the glossary loads and covers the §6 list.
```

### S5: Wire-up and audit
```
Read docs/SIMPLE-MODE.md fully. Make the app's Run write the policy pack (S1 PackWriter) with the explanations setting
(S2), and make "Open results" open the pack folder and select "00 Start here.docx". Then audit as a small-business owner:
answer the wizard for a hair salon that uses an AI booking chatbot and an AI image tool for social media posts, run it, and
read every file in the pack. List anything a non-specialist would not understand, anything that does not print cleanly, and
any wording that breaks DESIGN §3. Fix the code issues; for content wording, edit `plain` text only (status stays draft).
Also shorten `01 AI Policy.docx` to about 10 printed pages with explanations off (it is about 12 for Calisi Hotel and 18 with
explanations on, because it stitches 14 POL-AI-* policies together): merge sections that cover the same topic across policies,
drop clauses whose rule another included clause already states (keep the stricter one; list what you merged in your reply),
and keep one sign-off. Never drop a clause that is the only one implementing an applicable obligation.
```
