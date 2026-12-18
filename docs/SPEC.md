# Peritum Policy: specification

An offline AI governance and GRC generator. You describe a company (profile, AI systems and current controls)
and it produces the following, each with a traceable reason for every line:

- EU AI Act classification for each AI system (role, prohibited check, risk tier, transparency, GPAI)
- Which laws and frameworks apply, and why
- An obligations register with "in force as of" dates
- A tailored policy pack (DOCX + HTML)
- A unified control set with gap assessment and per-framework coverage
- A risk register: inherent → controls → residual, with a heat map and treatment plan
- Statements of Applicability (ISO 27001, ISO 42001), RACI, evidence checklist, 30/60/90 roadmap
- An HTML **study report** that cross-links everything: clause ↔ control ↔ requirement ↔ risk

The first user is the owner, who writes their own fictional companies to learn AI policy and GRC. Version 0.1 is a public
preview: all content stays `status: draft` until it is reviewed, and every output says so (see DISCLAIMER.md).

## 1. Principles
- **Content is data. Code is the engine.** All legal and GRC knowledge lives in versioned YAML under `content/`.
  The code holds no legal facts.
- **Hub-and-spoke mapping.** One Peritum control library (`PAI-*`) is the hub. Every framework requirement maps
  to controls, and policies implement controls. Add a framework = add requirements + mappings. No code change.
- **Rules, not AI.** Applicability, classification and risk come from explicit conditions. No model at runtime.
- **Honest uncertainty.** `needs_review` is a first-class result.
- **Not legal advice.** Every output carries the disclaimer, the content pack version, its hash and the as-of date.

## 2. Stack
| Part | Choice | Licence |
|---|---|---|
| Runtime | .NET 10, C# | MIT |
| YAML | YamlDotNet | MIT |
| Templates | Scriban | BSD-2 |
| Markdown subset → HTML/DOCX | Markdig (parse to AST, own renderers) | BSD-2 |
| DOCX | DocumentFormat.OpenXml | MIT |
| XLSX | ClosedXML | MIT |
| CLI | Spectre.Console.Cli | MIT |
| Tests | xUnit + Verify.Xunit (snapshots) | Apache-2.0 / MIT |

PDF: none in v1. Open the DOCX in Word and print to PDF. Choose a PDF library only before distribution.
UI: in v1 the HTML study report is the UI. It is static, opens from disk, works offline, and uses only vanilla JS
for filters and search. A WPF shell, the same as Protect, is milestone M10.

## 3. Repo layout
```
peritum-policy/
  AGENTS.md
  docs/                      SPEC, CONTENT-GUIDE, RISK-METHOD, TEST-COMPANY, BUILD-PLAN, DECISIONS
  content/
    pack.yaml                id, version, law_as_of, description
    vocab.yaml               controlled vocabularies (sectors, annex_iii areas, roles, markets...)
    facts.yaml               fact registry: every fact path, type, allowed values, description
    rules/
      euaia-classification.yaml
      applicability.yaml     which framework applies when
      derived-facts.yaml     facts computed from other facts
    frameworks/<fw>/
      framework.yaml         id, name, type (law|standard|framework), licence, version, url
      requirements.yaml      requirement catalogue
      timeline.yaml          (laws) applies_from dates per requirement group
    controls/<domain>.yaml   Peritum control library
    mappings/<fw>.yaml       requirement → controls
    policies/<policy-id>.yaml
    risks/<category>.yaml    risk scenario catalogue
    raci.yaml                default role assignments per control domain
    sources/<fw>/            official texts (source.yaml + units.json), imported by tools/import_sources.py
    evidence.yaml            evidence items per control
  companies/_template.yaml     every field, with comments: copy it to start a new company
  companies/c00-testbed.yaml   engine test fixture (docs/TEST-COMPANY.md)
  src/
    Peritum.Policy.Core/      model, conditions, classification, applicability, assembly, gap, risk, trace
    Peritum.Policy.Content/   YAML loading, validation, pack hashing
    Peritum.Policy.Render/    JSON, HTML (study report), DOCX, XLSX
    Peritum.Policy.Cli/       `peritum` command
  tests/
    Peritum.Policy.Core.Tests/      unit tests: conditions, classifier, risk maths
    Peritum.Policy.Content.Tests/   content integrity over the real content/ folder
    Peritum.Policy.Golden.Tests/    c00-testbed → explicit asserts + snapshot JSON + Markdown
  out/                        (gitignored) generated reports
  packs/                      archived content packs by version (zip + sha256)
```

## 4. Data model

### 4.1 Conditions (one tiny DSL, used everywhere)
```yaml
when:
  all:
    - { fact: org.eu_nexus, eq: true }
    - any:
        - { fact: system.annex_iii, contains: employment_recruitment }
        - { fact: system.decision_impact, in: [consequential] }
    - not: { fact: system.status, eq: retired }
```
Operators: `eq ne in contains gte lte exists`. Combinators: `all any not`. A missing `when` means always true.
Every `fact` must exist in `content/facts.yaml`, otherwise validation fails. Write your own evaluator (~200 lines,
fully unit-tested). Do not add an expression library. Evaluation returns `{result, facts_used}` for the trace.

### 4.2 Company file (`companies/*.yaml`)
```yaml
id: example-co                       # schema example only; see companies/_template.yaml
name: Example Co GmbH
fictional: true
as_of: 2026-10-01
profile:
  hq_country: DE
  employees: 120
  annual_turnover_eur: 14000000
  balance_sheet_eur: 9000000
  sectors: [software_saas]
  markets: [EU, US, US-NY]          # where products/services are offered
  establishments: [DE]               # where it has offices/legal entities
  public_body: false
  provides_public_service: false
  financial_entity_type: none        # none|credit_institution|payment|insurance|investment|...
  data:
    personal_data: true
    special_category: false
    children: false
    data_subjects_in: [EU, US]
    consumer_records_count: 0        # B2B
  risk_appetite: low                 # low|moderate|high
  voluntary_frameworks: [iso27001, iso42001, nist-ai-rmf]
  roles:                             # named roles used in policies and the RACI
    executive_owner: CEO
    ai_governance_lead: Head of Product Compliance
    dpo: External DPO
    ciso: CISO
ai_systems:
  - id: cv-ranker
    name: Example Rank
    description: Ranks job applicants against a vacancy profile.
    status: production               # planned|pilot|production|retired
    role: provider                   # provider|deployer|importer|distributor|product_manufacturer
    origin: in_house                 # in_house|vendor|vendor_finetuned|open_source
    vendor: null
    placed_on_market_in: [EU, US]
    output_used_in: [EU, US-NY]
    annex_i_product: none            # none|machinery|medical_device|ivd|toys|lifts|radio_equipment|...
    third_party_conformity: false
    annex_iii: [employment_recruitment]
    art6_3_derogation_claimed: false
    profiling: true
    interacts_with_natural_persons: false
    generates_synthetic_content: false
    deepfake: false
    emotion_recognition: false
    biometric: none                  # none|verification|identification_remote|categorisation
    context: [workplace]             # workplace|education|public_space|law_enforcement|consumer|healthcare|...
    gpai_model_provider: false
    gpai_systemic_risk: false
    open_source_licence: false
    affected_persons: [job_applicants]
    decision_impact: consequential   # minor|significant|consequential
    human_oversight: review_before_decision   # none|review_after|review_before_decision|human_decides
    personal_data: true
    special_category: false
    children: false
    art5_flags: []                   # see vocab.yaml prohibited_practice
controls:
  default: none                      # none|partial|implemented
  status:
    PAI-GOV-01: implemented
    PAI-SEC-03: partial
risk_overrides: []                   # reviewer's own scores, see docs/RISK-METHOD.md §5
```

### 4.3 Frameworks and requirements
```yaml
# content/frameworks/euaia/requirements.yaml
- id: euaia:art-26-1
  ref: "Art. 26(1)"
  title: Deployers use high-risk AI per instructions
  text: "Deployers of high-risk AI systems shall take appropriate technical and organisational measures..."  # law: quote allowed
  summary: Deployer must use high-risk systems according to the provider's instructions for use.
  applies_to: { roles: [deployer], tiers: [high] }
  applies_when: null                 # optional condition on system/org facts
  timeline_group: high_risk_annex_iii
  sources: [{ type: official, cite: "Regulation (EU) 2024/1689, Art. 26(1)", url: "https://eur-lex.europa.eu/eli/reg/2024/1689/oj" }]
  status: draft
```
For ISO/SOC 2 the `text` field is forbidden (the validator enforces this using the framework's `licence`).

### 4.4 Controls (the hub)
```yaml
- id: PAI-INV-01
  title: Maintain an AI system inventory
  objective: Every AI system in use or development is recorded with owner, purpose, role, risk tier and status.
  domain: inventory
  type: preventive                   # preventive|detective|corrective|directive
  applies_when: { fact: org.has_ai_systems, eq: true }
  test_procedure: Sample 5 systems from procurement and IT records; confirm each is in the inventory with all fields.
  evidence: [EV-INV-01, EV-INV-02]
  status: draft
```
Domains: governance, risk, inventory, data, development, oversight, transparency, third_party, incident,
literacy, monitoring, security, privacy, resilience, access, audit, hr.

### 4.5 Mappings
```yaml
# content/mappings/euaia.yaml
- requirement: euaia:art-26-1
  controls: [PAI-OVS-02, PAI-TPM-04]
  coverage: full                     # full|partial
  rationale: Operating per instructions is covered by the oversight procedure plus the vendor instructions register.
  source: peritum-analysis           # or an official crosswalk citation
  status: draft
```

### 4.6 Policies
```yaml
id: POL-AI-AUP
title: AI Acceptable Use Policy
applies_when: { fact: org.has_ai_use, eq: true }
owner_role: ai_governance_lead
review_cycle_months: 12
sections:
  - id: purpose
    heading: Purpose and scope
    clauses:
      - id: POL-AI-AUP-001
        text: |
          This policy sets the rules for how {{org.name}} staff and contractors use AI tools...
        implements: [PAI-GOV-02]
        sources: [euaia:art-4, nist-ai-rmf:GOVERN-2.2]
        when: null
        status: draft
```
Text uses a restricted Markdown subset: paragraphs, `-` and `1.` lists, **bold**, *italic*. Anything else fails
validation. Variables use `{{…}}` and must resolve against the variable registry (org name, roles, system names,
dates). A clause renders only if its `when` is true **and** its section/policy applies.

### 4.7 Risks
See `docs/RISK-METHOD.md`.

## 5. Engine pipeline
```
load pack → validate → load company → validate against facts.yaml
→ derive facts (rules/derived-facts.yaml)
→ classify each AI system (rules/euaia-classification.yaml)
→ applicability per framework (rules/applicability.yaml) → mandatory | voluntary | not_applicable | needs_review
→ requirement selection (applicable frameworks × system tiers/roles × timeline vs as_of)
→ control selection (mapped from selected requirements + controls whose applies_when is true)
→ gap assessment (control status from company file → per-requirement and per-framework coverage)
→ policy assembly (policies/clauses whose conditions hold; variables filled)
→ risk assessment (scenarios triggered → inherent → mitigations → residual → treatment)
→ outputs
```
Every step appends `TraceEntry { step, subject, rule_id, result, facts_used }` to the run trace.

### 5.1 EU AI Act classification (per system, in this order; every step traced)
1. **Scope (Art. 2):** EU nexus = placed on the EU market, or the deployer is established in the EU, or the output
   is used in the EU. Exclusions: military/defence/national security, scientific R&D only, personal
   non-professional use. Out of scope → stop.
2. **Role:** taken from the company file. Flag a possible Art. 25 role shift (rebranding, substantial modification
   or change of intended purpose of a high-risk system) as `needs_review`.
3. **Prohibited (Art. 5):** any `art5_flags` → `prohibited`. Derived flag: emotion recognition in a workplace or
   education context → Art. 5(1)(f), unless it is for medical or safety reasons (`needs_review`).
4. **High-risk via Annex I (Art. 6(1)):** the product is in Annex I **and** the AI is a safety component or is the
   product **and** third-party conformity assessment is required.
5. **High-risk via Annex III (Art. 6(2)):** listed area → high, unless an Art. 6(3) derogation is claimed.
   With profiling of natural persons → always high. A claimed derogation without profiling → `needs_review`
   (it must be documented, Art. 6(4)).
6. **Transparency (Art. 50):** interaction with people, synthetic content, deepfakes, emotion recognition or
   biometric categorisation. This is additive. It can apply together with high or minimal.
7. **GPAI (Art. 53–55):** model provider obligations, systemic-risk add-ons, and the open-source partial exemption.
8. Otherwise → `minimal`. Art. 4 AI literacy still applies to all providers and deployers in scope.

Output per system: `tier (prohibited|high|limited|minimal|out_of_scope)`, `transparency[]`, `gpai`, `role`,
`confidence (determined|needs_review)`, `reasons[]`.

## 6. Outputs (`peritum run companies/c00-testbed.yaml --out out/ --as-of 2026-10-01`)
```
out/c00-testbed/
  index.html                 study report (see 6.1)
  run.json                   everything, machine-readable (golden snapshot source)
  trace.json                 the decision trace
  policies/*.docx            one per applicable policy
  policies/*.md              the same content, for diffing
  registers.xlsx             sheets: AI Systems, Obligations, Controls & Gaps, Risk Register,
                             SoA-27001, SoA-42001, Evidence, RACI, Roadmap, Coverage, Disagreements
```
### 6.1 Study report (static HTML, one folder, works from file://)
Pages: Overview · AI systems & classification (with "why" trace) · Applicable frameworks (with why/why not) ·
Obligations (in force / upcoming as of date) · Policies (rendered, each clause shows its controls + sources on hover) ·
Controls & gaps (filter by framework/domain/status) · Risk register + 5×5 heat maps (inherent, engine residual, effective) · Disagreements (engine vs reviewer) ·
SoA · Roadmap · Crosswalk explorer (pick a requirement → controls → other frameworks' requirements) ·
**Review checklist** (every `needs_review` item, every `verify: true` source that the run touched, and every engine/reviewer risk disagreement).
Every page footer: disclaimer, pack id/version/hash, as-of date, "fictional company" badge when relevant.

## 7. CLI
```
peritum validate                         content integrity (exit 1 on any error)
peritum stats                            counts per framework/status, mapping coverage, verify flags
peritum run <company.yaml> [--as-of D] [--out DIR] [--formats html,docx,xlsx,json,md] [--edition study|clean]
peritum run-all companies/ [--out DIR]   all companies + an index.html linking them
                                         --edition clean writes client DOCX: policy text, document-control table, header and footer.
                                         The default edition is study, which also prints each clause id, status, controls and sources.
peritum explain <company.yaml> <subject> prints the trace for one system/requirement/clause/risk
peritum review-queue [--framework X]     lists draft/verify items, oldest first, for the human reviewer
peritum crosswalk <requirement-id>       requirement → controls → other frameworks
peritum pack                             zips content/ into packs/<id>-<version>.zip + sha256
```

## 8. Validation (`peritum validate`, also run as Content.Tests)
IDs unique, with prefixes matching the folder. Every reference resolves: mappings → requirements/controls,
clauses → controls/requirements, risks → controls. Every fact path is in the registry. Every `{{var}}` resolves.
Markdown is within the allowed subset. Every control maps to at least one requirement, and every requirement in a
framework marked `complete: true` has at least one mapping. Copyright: no `text` on `licence: proprietary`
frameworks, and `summary` ≤ 25 words. Expected requirement counts per framework (see CONTENT-GUIDE) match.
Timeline dates parse. No `approved` item depends on a `draft` item. Company `risk_overrides` follow RISK-METHOD §5.

## 9. Content pack versioning
`pack.yaml` has `version` (semver) and `law_as_of`. The hash is SHA-256 over sorted file paths + contents, with
normalised line endings. `run.json` stores the pack id, version and hash, so `peritum pack` archives make any past
run reproducible.
