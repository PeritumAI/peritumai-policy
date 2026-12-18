# Backlog

Work queued for later, in priority order. Each item is written so a coding agent can pick it up without extra context.
Read AGENTS.md first. Move an item to "Done" with the commit hash when it lands.

## Queue

### B3. Colorado AI Act and NYC DCWP rules: official text (needs a manual download)
**Why:** the official sites block automated downloads (leg.colorado.gov answers 403/406, rules.cityofnewyork.us answers 403).
The tools must not get around that. The 18 Colorado quotes are AI-drafted and `verify: true`, and their notes say
SB 26-189 (2026) repealed and re-enacted the provisions, so they may quote replaced text. The 3 DCWP-rule quotes were
removed on 2026-10-09.
**Owner step (2 minutes, in a normal browser):** save these PDFs into `%TEMP%\peritum-sources\`:
1. Colorado SB 24-205 signed act, as `co_sb24_205.pdf` (leg.colorado.gov, bill SB24-205, "Signed Act").
2. Colorado SB 26-189 signed act, as `co_sb26_189.pdf` (the 2026 repeal and re-enactment).
3. NYC DCWP notice of adoption for AEDT rules (6 RCNY 5-300 to 5-304), as `nyc_dcwp_aedt_rules.pdf` (rules.cityofnewyork.us).
**Agent step:** add Colorado and DCWP parsers to `tools/import_sources.py` that read those cached files (same pattern as
`import_nyc`), extend `UNIT_MAP` in `tools/sync_quotes.py`, re-run both tools, and check the Colorado requirement list
against SB 26-189: the provisions may have moved, so requirement ids, refs and summaries may need updating (status stays draft).
**Done when:** validate and tests are green, and every Colorado and DCWP quote is official or explicitly removed with a reason.

### B4. IR pack: Incident Response Plan, reporting matrix, Respond profile export (feature)
**Why:** the operational IR plan and a hand-off to PeritumAI Respond (the incident app), using the fact-checked shared
regimes from `../peritumai-ir-guide/content/`. **Plan with milestone prompts R0–R3:** `docs/IR-PACK-PLAN.md`.
**Depends on:** IR guide kit Phase 1. **Done when:** R3's owner checks pass.

### B6. Proposed rules to watch (feature, design first)
**Why:** users want early warning about rules that are proposed but not law yet. First item: the NYC DCWP proposed rules on
automated customer service systems (6 RCNY 5-02 and 5-310 to 5-312: disclose the bot at the start, offer a way to reach a
human), notice of public hearing for 19 November 2026, saved in the importer cache as `nyc_dcwp_acss_proposed.pdf`
(lasting copy: `../law-sources/`).
**Rules:**
- A proposed rule never changes applicability, the obligations register, gaps, risks or policy text. It appears only in a
  separate "Proposed rules to watch" list.
- Each item carries exactly this line: "Proposed rule, not law yet. It does not change your results." No expected dates,
  no "we will update", no "coming soon" (public-text rule).
- Quotes only from the imported official proposal (AGENTS.md rule 11). When a proposal is adopted it moves into a normal
  framework; when it is withdrawn it is deleted.
- Shown for a company only when its recorded facts make it relevant (for this item: a New York City market and a
  customer-facing chatbot). Use existing facts; where relevance needs judgment, list it as "might be relevant".
- Reuse the word "watchlist" from the IR pack plan (R2) if the two lists can share one shape.
**Steps:** (1) design report `docs/B6-DESIGN.md`, no code: data shape, where it shows (Library, report, pack), facts used,
exact wording; the owner approves it. (2) Build it.
**Depends on:** B3 (same importer and NYC source folder).

## Done

### B5. Machinery is Annex I Section B (Digital Omnibus)
**Done:** `f607b7ec30b5f2af243e3676684d7c6535b22b07`. Machinery is Annex I Section B under the Digital Omnibus on AI (Regulation (EU) 2026/1744). The Annex I step no longer returns tier high for machinery alone. The result is needs_review (Art. 2(2)), and later steps still run. A medical device with the same answers stays high.

### B2. Official law and framework texts, offline (feature)
**Why:** the existing `text` quotes were written from AI memory. A check on 2026-10-02 against the official EU AI Act text found
only 18 of 32 quotes match exactly. 5 partly match and 9 are not found (e.g. Art. 6(1), 16, 25, 27; some misses are list
formatting). A wrong quote of the law is worse than none.

**What to build:**
1. **Source library** `content/sources/<fw>/`: official texts split into units (article, paragraph, point, recital, annex,
   or NIST subcategory). Each unit has a stable id and anchor. Each source file records the official URL, retrieval date,
   SHA-256 of the downloaded file, edition/consolidation date and licence note.
2. **Importer** (`peritum import-sources`, or a script in `tools/`) that downloads and parses the sources. Network is used
   **only** by this build-time command. The app and tests stay offline and read the stored files.
3. **Quotes from the source only:** requirement `text` is filled or replaced from the source library by reference
   (`source_unit: euaia:art-26-1`). A validator rule and a test fail if any stored `text` is not found word for word
   (after whitespace and quote-mark normalisation) in its source unit. Fix or remove the 14 mismatching EU AI Act quotes this way.
4. **Reader:** Library → "Law texts" tab in the desktop app and a "Sources" page in the HTML report. Full text with search,
   table of contents and links from each requirement to its unit and back ("requirements that cite this article").
5. **Attribution on every page that shows source text**, e.g. "© European Union, https://eur-lex.europa.eu. Only the
   Official Journal version is authentic." / "NIST, public domain in the United States."

**Sources and licence rules:**
| Source | Include | Notes |
|---|---|---|
| EU AI Act (consolidated incl. Reg. (EU) 2026/1744), GDPR, NIS2, DORA | Full text | EU reuse under Commission Decision 2011/833/EU, with attribution. The working endpoint (tested): `http://publications.europa.eu/resource/celex/<CELEX>` with headers `Accept: application/xhtml+xml`, `Accept-Language: eng`. EUR-Lex HTML URLs return an empty 202 (bot protection). AI Act CELEX 32024R1689; the consolidated version is a `0`-prefixed CELEX with a date suffix (check the current one). |
| NIST AI RMF 1.0, NIST AI 600-1, NIST CSF 2.0 | Full text | US government works, public domain in the US. Prefer NIST's machine-readable exports (CSF 2.0 Reference Tool export, AI RMF Playbook data) over PDF parsing. |
| NYC Local Law 144 + DCWP rules, Colorado AI Act bills (SB 24-205 and amendments), CCPA (Cal. Civ. Code 1798.100 ff.) + CPPA regulations | Official government text | Take from government sites (legislature, CPPA, NYC), not commercial publishers whose compilations can be copyrighted. These are PDFs and web pages, so they are the second step. |
| OECD AI Principles | Summary + link only | © OECD. Reuse with attribution is allowed, but leave out until the distribution licence is decided. |
| ISO/IEC 27001, 42001, 23894; AICPA SOC 2 | Never | Copyrighted. ID + own-words summary only (AGENTS.md rule 3). |

**Order:** (1) EU laws + NIST, then (2) US state/city texts.
**Done when:** validate + tests green, the quote-match test passes for every public framework, the reader works offline in the
app and the report, and every page that shows source text carries attribution.
**Done 2026-10-09:** official texts imported for 9 frameworks (EU AI Act consolidated 2026-07-27, GDPR, NIS2, DORA, NIST CSF 2.0,
AI RMF 1.0, AI 600-1, CCPA + CPPA regulations, NYC LL144). 331 quotes now official. The validator rejects non-official quote
lines (`OfficialSourceTests`). Library > Law texts reader in the app, plus a "Law texts" page in each report with attribution.
Quotes the agents had wrong included: GDPR Art. 5 (reworded lead-ins), DORA Art. 5 ("in place" dropped), EU AI Act Art. 5
and 6(1) (paraphrased), CCPA $26,625,000 (a CPI notice figure presented as statute text). Colorado and the DCWP rules moved to B3.

### B1. Library page does not scroll (bug, desktop app)
**Reported 2026-10-02 by the owner:** on the Library page the mouse wheel does not scroll.
**Likely cause:** `src/Peritum.Policy.App/Views/LibraryView.xaml` puts ListBoxes (`FrameworkList`, `ControlList`, crosswalk lists)
inside an outer `ScrollViewer`. Each ListBox has its own ScrollViewer, which swallows mouse-wheel events, and the outer one
never scrolls. This is a common WPF trap.
**Fix options:** (a) remove the outer ScrollViewer and let each ListBox scroll in a star-sized row, or (b) replace the ListBoxes
with ItemsControl where selection is not needed, or (c) forward `PreviewMouseWheel` from the inner lists to the outer
ScrollViewer. Prefer (a) where a list can be long, because it also keeps UI virtualisation. Check every other view with the same
pattern (`grep -n "ScrollViewer" src/Peritum.Policy.App/Views/*.xaml`).
**Done when:** the wheel, the scrollbar and the keyboard (PageUp/PageDown) scroll every Library tab at 100% and 150% scaling, and
the same holds on the other pages. Republish the desktop shortcut build afterwards:
`dotnet publish src/Peritum.Policy.App -c Release -o dist/app`.
**Done 2026-10-09:** removed the outer ScrollViewer in LibraryView (option a), pixel scrolling on all long lists; `LibraryScrollTests` proves the lists scroll with the wheel at 1180×760 and fails on the old layout. Other views checked: none nest a ListBox in a ScrollViewer.
