# Test company (development fixture)

One fictional company, `companies/c00-testbed.yaml`, used to test the engine and look at real output while building.
It is designed to hit every main branch of the classifier, applicability, policy assembly and risk engine.
It is **not** a study case. The owner writes the study companies themselves, using `companies/_template.yaml`.

Golden tests assert the **bold** items explicitly. Items marked (R) must come out as `needs_review`.
Nothing here asserts a legal date. Dates are read from `content/frameworks/euaia/timeline.yaml`,
so in-force/upcoming status is tested against that file, never hard-coded.

## Testbed Industries Ltd (fictional)
- HQ and establishment: Ireland (IE). 450 employees. Turnover €60M.
- Sector: `retail_ecommerce` (own web shop, not a marketplace). Markets: EU, US, US-CA.
- Personal data: yes. EU and US data subjects. 150,000 California consumers. No special-category data, no children.
- `financial_entity_type: none`. Not a public body. Does not provide public services.
- Voluntary frameworks: `iso27001`, `iso42001`, `nist-ai-rmf`. SOC 2 not selected.
- Risk appetite: `low`.
- Roles: CEO (executive owner), Head of Risk (AI governance lead), DPO, CISO.
- Control statuses: a fixed mix over the whole library (68 implemented, 55 partial, 46 none): strong IT security and privacy,
  mixed governance and risk, immature AI development, oversight, transparency and literacy.

| System | Facts | Expected |
|---|---|---|
| `hire-rank` | In-house, used on the company's own job applicants, ranks candidates, profiling, decision_impact consequential, human review before decision | **high (Annex III employment), role provider + deployer, determined (profiling blocks Art. 6(3))** |
| `cv-parser` | In-house, extracts structured fields from CVs, Annex III employment area, `art6_3_derogation_claimed: true`, no profiling | **(R) needs_review: claimed derogation must be documented (Art. 6(4))** |
| `help-bot` | Vendor chatbot, customer-facing in EU and US | **limited: Art. 50(1) transparency, deployer** |
| `mood-monitor` | Planned, vendor, emotion recognition on call-centre staff voices, context workplace | **prohibited (Art. 5(1)(f))** |
| `code-assist` | Vendor coding assistant, internal staff only | **minimal** |

## Expected engine results
Classification: see the table. **Art. 4 AI literacy applies to the organisation.** No GPAI duties.

Applicability:
- **euaia = mandatory**, **gdpr = mandatory**, **dora = not_applicable** (no financial entity).
- **iso27001, iso42001, nist-ai-rmf = voluntary**. **soc2 = not_applicable ("not selected")**.
- **co-aia = not_applicable**, **nyc-ll144 = not_applicable** (no Colorado/NYC market).
- ccpa: result comes from the threshold data in content (verify-flagged). The test asserts only that a result with a reason exists.
- **nis2 = not_applicable**: retail_ecommerce (own shop, not a marketplace) is not an NIS2 Annex I or II sector.

Requirements: **hire-rank selects provider obligations (Art. 9–17) and deployer obligations (Art. 26).**
**No FRIA (Art. 27): private company, no public service, not an Annex III 5(b)/(c) system.**

Policies: **POL-AI-DEV, POL-AI-PMM, POL-AI-TRN, POL-AI-AUP, POL-AI-LIT present.** **POL-AI-GPAI absent.**

Risks: **RSK-LEGAL-00 present for mood-monitor at Critical 25, unreduced.** **At least one fairness risk on hire-rank.**
**Every risk above appetite (low → residual ≥ 5) has a proposed treatment.**

Reviewer overrides in the fixture (to test RISK-METHOD §5):
- **RSK-FAIR-01** on hire-rank. Engine residual likelihood is 1 and impact is 4 (score 4, Low). The override sets residual likelihood to 3 and leaves impact to the engine, so the effective score is 12 (High). **Engine score unchanged, effective score higher, disagreement flagged because the band changes.**
- **RSK-SAF-01** on code-assist does not trigger. **Listed as a reviewer-added risk under catalogue trigger gaps.**

Outputs: **run.json, trace.json, policies/*.md and *.docx, registers.xlsx (incl. Disagreements sheet), index.html all produced.** **The same
input run twice gives byte-identical run.json and policies/*.md.**
