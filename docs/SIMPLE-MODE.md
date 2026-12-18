# Simple mode, Expert mode, explanations, and the printable policy pack

Decided by the owner on 2026-10-19. The goal: a small-business owner can draft an AI policy for their business, print it,
and know what they did, without being a GRC professional. GRC professionals keep everything they have now.

**The engine and content stay as they are.** This work changes the way in (questions, navigation) and the way out
(documents). Everything is offline. The wording rules of DESIGN §3 still apply (no "compliant", "certified", "legal advice").

## 1. Decisions
| # | Decision |
|---|---|
| D1 | Two modes: **Simple** (default for new installs) and **Expert** (today's app). The switch is always visible. |
| D2 | **GRC terms stay**: control, framework, requirement, risk register, DPIA, FRIA, SoA. They are explained, not renamed. |
| D3 | **Less formal tone**: "must" instead of "shall", "you" and "your staff", sentences under about 20 words, one rule per sentence. |
| D4 | **Explanations on/off**: one button controls every "why" text in the app, and the outputs follow it. |
| D5 | **Controls handbook**: one Word document with one control per page (not one file per control). |
| D6 | **Printable first**: everything in the main pack is Word, A4/Letter portrait, and prints without cut-off columns. Excel moves to the specialist folder. |
| D7 | No PDF export yet (see DECISIONS D6). Word prints, and "Save as PDF" in Word covers emailing. |

## 2. Mode switch (app)
- A segmented control **Simple | Expert** at the top of the sidebar, under the wordmark. It is always visible, in both themes
  and when the sidebar is collapsed (icons: Simple `E80F`-style home / Expert `E9D9`-style settings, confirm glyphs).
- The choice is saved in settings.json (`mode: simple|expert`) and mirrored in Settings › Appearance.
- Switching never loses data. The same company file and the same run results are used in both modes.
- The owner tests both modes: switching must be instant (no restart), work from any page (landing on the nearest page
  that exists in the new mode), and be possible as often as wanted. A UI test switches back and forth on every page.
- **Simple mode sidebar:** Companies · *(open company)* Questions · Your policy pack · Policies · Controls · Risks · Help · Settings.
  Hidden in Simple mode: Library, Review, Frameworks page (its content is summarised in "Your policy pack"), SoA, Roadmap, the trace.
- **Expert mode sidebar:** exactly today's sidebar.
- The company editor (form) is Expert. In Simple mode the "Questions" page (the wizard, §4) edits the same company file.

## 3. Explanations button (app and outputs)
- A toggle in the page header next to Run: **"Show explanations"** (on) / **"Hide explanations"** (off). Saved in settings.json
  (`explanations: true|false`). Default on.
- **When on:** "Why?" buttons and reason texts, help text under every question and form field, framework reasons, risk
  modifiers and mitigations, and glossary tooltips on GRC terms.
- **When off:** only results and the actions to take.
- **Outputs follow the setting at run time:** on gives the study edition of DOCX (clause references, implements, sources, and a
  "Why this applies to you" box per section); off gives the clean edition (`--edition clean`, already built). The HTML report
  gets the same toggle as a button (report.js) and starts in the state chosen in the app.

## 4. Questions (Simple mode wizard)
About 12–15 screens, one topic per screen, with a progress bar, Back / Next / Save and continue later. Each answer maps to
existing company-file facts. **No new facts in the engine.** "I don't know" is always offered where the schema allows it, and
leads to `needs_review` (the engine never guesses).

| # | Question (plain words) | Fills |
|---|---|---|
| 1 | What is your business called, and in which country is it based? | name, id (auto), hq_country, establishments |
| 2 | Where are your customers? (tick all) | markets |
| 3 | How many people work for you, and roughly your yearly turnover? | employees, annual_turnover_eur, balance_sheet_eur ("I don't know" allowed) |
| 4 | What does your business do? (pick the closest) | sectors |
| 5 | Are you a public body, or do you provide a public service? | public_body, provides_public_service |
| 6 | Do you handle personal data? Health data or other sensitive data? Children's data? | data.* |
| 7 | Which AI tools do you use or plan to use? (add one per tool: name, what it's for, bought or built in-house) | ai_systems[].name/description/origin/status |
| 8 | For each tool: does it make or help make decisions about people (hiring, credit, insurance, school, benefits)? | annex_iii, decision_impact, affected_persons, profiling |
| 9 | For each tool: does it talk to customers, create images/video/voice/text, or read emotions? | interacts_with_natural_persons, generates_synthetic_content, deepfake, emotion_recognition, context |
| 10 | For each tool: does a person check its output before it affects someone? | human_oversight |
| 11 | Who is responsible? (owner, AI lead, data protection contact, IT/security contact) | roles |
| 12 | Which safety measures do you already have? (short checklist by topic, default "not yet") | controls (domain-level bulk statuses) |
| 13 | How cautious do you want to be with risk? (careful / balanced / relaxed) | risk_appetite (low / moderate / high) |
| 14 | Do you want to follow a standard as well? (ISO 42001, ISO 27001, NIST AI RMF, none) | voluntary_frameworks |

Last screen: a summary of the answers with Edit links, then **Create my policy pack** (= Run).

## 5. The policy pack (outputs)
Folder: `<output>\<Company name> – AI policy pack – <as-of date>\` (the human name, not the id; illegal path characters
removed). The specialist files go in a subfolder.

| File | Contents | Notes |
|---|---|---|
| `00 Start here.docx` | 1–2 pages: what this pack is · your AI tools and what each one means for you (one line each) · which laws and frameworks apply, in plain words · your 5 most important next steps · how to adopt the pack (who signs, who gets a copy, review date) · disclaimer | The page a business owner reads first |
| `01 AI Policy.docx` | **One combined policy**: purpose and scope, roles, allowed and forbidden uses, data, transparency, human oversight, buying AI tools, incidents, training, review. Built from the applicable clauses of the POL-AI-* policies, in plain-tone wording (§6). Sign-off block. 5–10 pages. | Replaces 14 separate AI policy files in the main pack |
| `02 Staff AI rules.docx` | One page: do's and don'ts for staff, with the contact person | To print and hand out |
| `03 AI tools register.docx` | Portrait table, at most 5 columns: tool · used for · owner · risk level (chip text) · what applies | Landscape only if it does not fit |
| `04 Action plan.docx` | Checklist with ☐ boxes: action · why (only when explanations are on) · owner · due by (30/60/90 days) · done date | From the roadmap |
| `05 Training record.docx` | AI literacy sign-off sheet (Art. 4 where it applies): name · role · date · signature lines | Shown only when Art. 4 applies; otherwise a general version |
| `06 Controls handbook.docx` | One control per page: what it means · why you need it (the laws and frameworks it covers) · your status · evidence to keep. Grouped by domain, with a clickable table of contents | GRC term kept: "control" |
| `07 Risk register.docx` | Portrait or landscape table of the risks above appetite, then the rest; band chips as text | The full register stays in the XLSX |
| `Details for specialists\` | Today's output: index.html study report, all separate policies (DOCX + MD), registers.xlsx, run.json, trace.json | Unchanged, except the XLSX print settings below |

**XLSX print settings (specialist folder):** landscape, fit all columns to one page wide, header row repeated on every page,
wrap text, narrow margins, a page footer with company · sheet · page X of Y.

**Every main-pack document** has the company name and document title in the header; the disclaimer, pack version and
as-of date in the footer; page numbers; real Word heading styles (navigation pane and TOC work); and Calibri 11.

Expert mode writes the same pack. Expert users can also switch the folder layout to "specialist only" in Settings.

## 6. Tone (content)
- New optional field on policy clauses: `plain:`, the same rule in less formal wording. When it is missing, `text` is used.
  It uses the same `{{variables}}` as `text`. The validator checks that `plain` uses no variable `text` does not use, and keeps
  the Markdown subset.
- Style for `plain`: "must" not "shall", "you"/"your staff", sentences under about 20 words, one rule per sentence, no Latin,
  and GRC terms kept and explained once in a glossary at the end of `01 AI Policy.docx`.
- The combined AI Policy (§5) and the Staff rules use `plain`. The separate policies in the specialist folder keep `text`.
- A glossary file `content/glossary.yaml` (term, one-sentence plain definition, source) feeds the tooltips (§3) and the
  policy glossary. GRC terms: control, framework, requirement, risk register, risk appetite, residual risk, DPIA, FRIA,
  provider, deployer, high-risk AI system, AI literacy, human oversight, SoA, evidence.

## 7. Done when
- The mode switch and the explanations button are visible on every page in both themes; contrast and forbidden-words tests pass.
- A UI test answers the wizard for a small fictional business, runs it, and finds every file in §5 in the pack folder.
- Each main-pack DOCX opens with heading styles; the tools register and action plan have at most 5 columns in portrait.
- The XLSX has the print settings in §5.
- With explanations off, no "Why"/reason/source text appears in the app or in the clean DOCX; with them on, it does.
- Calisi Hotel and c00-testbed run in both modes. Golden snapshots are updated in the milestone that changes them, and nowhere else.
