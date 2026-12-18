# Content guide: frameworks, licensing, authoring, review

## 1. Frameworks in v1

| fw id | Name | Type | Licence rule | Catalogue depth | Expected count check |
|---|---|---|---|---|---|
| `euaia` | EU AI Act, Reg. (EU) 2024/1689 | law | public, quote + cite | Every obligation-bearing article/paragraph for providers, deployers, importers, distributors, GPAI; Art. 4, 5, 6, 9–17, 20, 22, 26, 27, 49, 50, 53–55, 72, 73 at minimum | none (curated) |
| `nist-ai-rmf` | NIST AI RMF 1.0 (AI 100-1) | framework | public domain | All subcategories | **72** |
| `nist-ai-600-1` | NIST Generative AI Profile | framework | public domain | 12 GAI risks + suggested action IDs referenced by risk | **12** risks |
| `iso42001` | ISO/IEC 42001:2023 | standard | **proprietary**: ID + own summary only | Clauses 4–10 + Annex A | Annex A **38** |
| `iso23894` | ISO/IEC 23894:2023 | standard | **proprietary** | Clause-level only | none |
| `iso27001` | ISO/IEC 27001:2022 | standard | **proprietary** | Clauses 4–10 + Annex A | Annex A **93** |
| `nist-csf-2` | NIST CSF 2.0 | framework | public domain | All subcategories | **106** |
| `soc2` | AICPA Trust Services Criteria (SOC 2) | criteria | **proprietary** | CC1–CC9 + A, C, PI, P series by ID | none |
| `gdpr` | GDPR, Reg. (EU) 2016/679 | law | public | Controller/processor obligations incl. Art. 5, 6, 9, 13–15, 22, 24, 25, 28, 30, 32–37 | none |
| `nis2` | NIS2, Dir. (EU) 2022/2555 | law | public | Art. 20, 21(2)(a)–(j), 23; scope via Art. 2–3 + Annex I/II | none |
| `dora` | DORA, Reg. (EU) 2022/2554 | law | public | ICT risk mgmt, incident reporting, testing, third-party (Art. 5–30 selected) | none |
| `co-aia` | Automated decision-making technology in consequential decisions (Colorado SB 26-189) | law | public | Developer documentation, deployer records and notices, consumer correction and human review | none, `verify` the gap before 2027-01-01 |
| `nyc-ll144` | NYC Local Law 144 (AEDT) | law | public | Bias audit, notice, publication | none |
| `ccpa` | CCPA/CPRA + CPPA regulations (incl. ADMT, risk assessment) | law | public | Applicability thresholds, ADMT/risk-assessment duties | none, `verify` the thresholds and dates |
| `oecd-ai` | OECD AI Principles | principles | check OECD terms; summary only | 5 values + 5 recommendations | **10** |

**Later. Content only, no code change needed:** ISO/IEC 27701, ISO/IEC 42005/42006, HIPAA, PCI DSS (proprietary),
UK GDPR/DPA 2018 detail, Canada, Singapore Model AI Governance Framework, Korea AI Basic Act, China GenAI measures,
NIST SP 800-53 Rev. 5 (public domain, large), CIS Controls (CC BY-NC-ND, IDs only), SCF (CC BY-ND, IDs only),
OWASP LLM Top 10 (CC BY-SA, IDs only), MITRE ATLAS (check licence).

**Counts are tests.** If a catalogue has a wrong count, the test fails, so the catalogue cannot silently miss or
invent items.

## 2. Sources of truth (use these, in this order)
1. Official text: EUR-Lex (EU acts), NIST CSRC / AIRC, state legislature sites, NYC DCWP rules.
2. Official crosswalks: NIST publishes AI RMF crosswalks (incl. to ISO/IEC 42001) and CSF 2.0 informative
   references. They map framework to framework, never to Peritum controls, so a mapping to a PAI control is always
   Peritum analysis. Cite a crosswalk as `source: "peritum-analysis, informed by <citation>"`, never as the source itself.
3. `../eu-ai-act/act-reference-data.md` (owner's own verified notes).
4. Peritum analysis. Mark `source: peritum-analysis`. These are the items the reviewer must read most carefully.

## 2a. Official texts in the pack (backlog B2, 2026-10-09)
`tools/import_sources.py` downloads official texts once, at build time, into `content/sources/<fw>/`. The app stays offline.
`tools/sync_quotes.py` sets each requirement's `text` from its unit. Points carry their paragraph's opening words. Article-level
requirements get the first paragraph. The validator checks every quote line against the official text.

| Source | Where from | Notes |
|---|---|---|
| EU AI Act (consolidated 2026-07-27), GDPR, NIS2, DORA | EU Publications Office (`publications.europa.eu/resource/celex/...`) | EUR-Lex HTML URLs block scripts; this endpoint does not |
| NIST CSF 2.0 | NIST CPRT JSON export | 106 subcategories + implementation examples |
| NIST AI RMF 1.0, NIST AI 600-1 | NIST PDFs | AI RMF Playbook wording differs from AI 100-1; the PDF is authoritative |
| CCPA statute + CPPA regulations | cppa.ca.gov PDFs | The regulations PDF is the Agency-approved text with "[OAL to fill in ...]" date placeholders |
| NYC Local Law 144 and DCWP rules (6 RCNY 5-300 to 5-304) | NYC Council Legistar PDF, plus the DCWP notice of adoption read from the importer cache | rules.cityofnewyork.us blocks downloads; the rules PDF is not fetched |
| Colorado SB 26-189 | Enrolled act read from the importer cache | leg.colorado.gov blocks downloads; the enrolled PDF is not fetched. New law is stored in the capitals the act prints |

## 3. Things that MUST carry `verify: true` until the reviewer checks them against the official source
- Every EU AI Act date in `euaia/timeline.yaml`. The Digital Omnibus proposals may change high-risk
  application dates. Store the date in force on `law_as_of` and the proposal separately as `proposed_change`.
- Whether any repealed SB 24-205 duty applied from 30 June 2026 through 31 December 2026. SB 26-189 applies to consequential decisions made on or after 1 January 2027 and does not decide that gap.
- CCPA monetary thresholds (CPI-adjusted) and ADMT/risk-assessment regulation dates.
- NIS2 national transposition differences (the engine only flags them as `needs_review`).
- The GPAI systemic-risk threshold value and any Commission guideline references.

## 4. ID conventions
- Requirements: `<fw>:<ref>`, lowercase, dashes → `euaia:art-50-2`, `gdpr:art-35-1`, `nist-ai-rmf:GOVERN-1.1`,
  `nist-csf-2:GV.OC-01`, `iso27001:A.5.15`, `iso27001:cl-6.1.2`, `iso42001:A.6.2.4`, `soc2:CC6.1`.
- Controls: `PAI-<DOM>-NN`. DOM ∈ GOV RSK INV DAT DEV OVS TRN TPM INC LIT MON SEC PRV RES ACC AUD HR.
- Policies: `POL-<AREA>-<NAME>`, clauses `<policy-id>-NNN`.
- Risks: `RSK-<CAT>-NN`. Evidence: `EV-<DOM>-NN`.

## 5. Volume targets for v1
| Item | Target |
|---|---|
| Controls (PAI-*) | 130–160 |
| Requirements (all frameworks) | ~650 |
| Mappings | every requirement of `complete: true` frameworks mapped |
| Policies | 20 (list below) |
| Clauses | 350–500 |
| Risk scenarios | 70–90 |
| Evidence items | 1 or more per control |

### Policy pack
AI: `POL-AI-AUP` Acceptable Use · `POL-AI-GOV` Governance Charter & Roles · `POL-AI-RISK` AI Risk Management Procedure ·
`POL-AI-INV` Inventory & Classification Procedure · `POL-AI-IA` AI Impact Assessment (incl. FRIA, DPIA link) ·
`POL-AI-DATA` AI Data Governance · `POL-AI-DEV` AI Lifecycle & Development (providers) · `POL-AI-OVS` Human Oversight ·
`POL-AI-TRN` Transparency & Disclosure · `POL-AI-TPM` Third-Party AI Procurement · `POL-AI-INC` AI Incident & Serious Incident Reporting ·
`POL-AI-LIT` AI Literacy & Training · `POL-AI-GPAI` GPAI Model Provider (conditional) · `POL-AI-PMM` Post-Market Monitoring (high-risk providers).
Security/privacy: `POL-SEC-ISP` Information Security Policy · `POL-PRV-DP` Data Protection · `POL-SEC-IR` Incident Response ·
`POL-SEC-TPRM` Third-Party Risk · `POL-SEC-AC` Access Control · `POL-RES-BCM` Business Continuity & ICT Resilience.

## 6. Authoring rules (for agents and humans)
- Policies say **what** and **who**, with "must/shall". Procedures say **how**. Keep each clause to one obligation.
- Policy text is in your own words. Even for EU law, do not paste articles into policies. Cite them in `sources`.
- Plain English, global audience. No country-specific formats unless the clause is jurisdiction-gated.
- Conditional clauses beat generic ones: gate high-risk-only text on tier, provider-only text on role, and so on.
- AI-drafted content is acceptable **only** as `status: draft`. Reviewing it is the study work. See §7.

## 7. Review workflow (this is how you study)
1. `peritum review-queue --framework euaia` lists items.
2. Open the official source and compare. Edit the YAML.
3. Set `status: reviewed`, `reviewed_by: <initials>`, `reviewed_on: <date>`, and optionally `review_note`.
   Clear `verify` when it is confirmed.
4. `approved` = reviewed + used on a real case, or second-checked.
5. Study reports show the status as a badge on every clause, mapping and requirement, so you always know what is
   still AI-drafted.

Suggested review order: EU AI Act classification rules → EU AI Act requirements + timeline → controls → EU AI Act
mappings → AUP/Governance/Inventory policies → risk catalogue → NIST AI RMF → ISO 42001 → everything else.
