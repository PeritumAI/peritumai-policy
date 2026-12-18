# Risk method

Aligned in structure with ISO 31000 / ISO/IEC 23894 (identify → analyse → evaluate → treat) and NIST AI RMF MAP/MEASURE/MANAGE.
The method is deterministic and explainable. It is a study and planning tool, not an actuarial model.

## 1. Two levels
- **Organisation risks** are evaluated once (e.g. shadow AI, no AI inventory, AI literacy gap, vendor concentration).
- **System risks** are evaluated per AI system whose trigger is true (e.g. discriminatory outcomes in a hiring model).

## 2. Scenario catalogue (`content/risks/*.yaml`)
```yaml
- id: RSK-FAIR-01
  title: Discriminatory outcomes in automated candidate ranking
  level: system
  category: fairness              # fairness|privacy|security|safety|transparency|accountability|reliability|ip|legal|third_party|operational|information_integrity|environmental
  description: Ranking model systematically disadvantages applicants with protected characteristics.
  trigger:
    all:
      - { fact: system.affected_persons, contains: job_applicants }
      - { fact: system.decision_impact, in: [significant, consequential] }
  base: { likelihood: 3, impact: 4 }
  modifiers:
    - { when: { fact: system.human_oversight, eq: none }, likelihood: +1, reason: No human review of outputs }
    - { when: { fact: system.origin, eq: vendor }, likelihood: +1, reason: Limited visibility into training data }
    - { when: { fact: org.markets, contains: US-NY }, impact: +1, reason: Regulated AEDT exposure (NYC LL144) }
  mitigations:
    - { control: PAI-DAT-04, reduces: likelihood, by: 1 }   # bias testing
    - { control: PAI-OVS-01, reduces: likelihood, by: 1 }   # human oversight procedure
    - { control: PAI-TRN-03, reduces: impact, by: 1 }       # notice + contest route
  frameworks: [nist-ai-600-1:harmful-bias-homogenization, nist-ai-rmf:MEASURE-2.11, euaia:art-10-2, nyc-ll144:bias-audit]
  owner_role: ai_governance_lead
  status: draft
```

## 3. Scoring
- Likelihood (L) and impact (I) are 1–5, with the scale definitions in `content/risks/scales.yaml`.
- **Inherent:** `L0 = clamp(base.L + Σ modifiers.L, 1, 5)` and the same for `I0`.
- **Control credit:** for each mitigation, `credit = by × w`, where `w = 1.0` if the control is `implemented`,
  `0.5` if `partial`, and `0` if `none`. Per dimension: `reduction = floor(Σ credit)`, capped at **3**.
- **Residual:** `L1 = max(1, L0 − reductionL)`, `I1 = max(1, I0 − reductionI)`.
- **Score** = L × I. Bands: **Low 1–4 · Medium 5–9 · High 10–16 · Critical 20–25**.
  (A 5×5 product can never be 17–19, so the bands are complete.)
- **Appetite threshold** (from `profile.risk_appetite`): low → treat if residual ≥ 5, moderate → ≥ 10,
  high → ≥ 15.
- **Prohibited-practice override:** any system classified `prohibited` creates `RSK-LEGAL-00`
  (Critical 25, no mitigation reduces it, treatment = cease/redesign).

## 4. Treatment
For each risk above the threshold the engine proposes:
- **Mitigate:** the mitigations whose control status is `none` or `partial`, ordered by credit.
- Target residual if all proposed controls are implemented. This is calculated, not guessed.
- Owner (from `owner_role`), and a roadmap bucket: Critical → 30 days, High → 60, Medium → 90.
- Accept/transfer/avoid are not chosen by the engine. The register has a column for the reviewer's decision.

## 5. Reviewer overrides (human judgment next to the engine)
The reviewer can record their own scores in the company file. The engine score is **never** changed or hidden.
Both are shown side by side, and the difference is what you study.

```yaml
# in companies/<id>.yaml
risk_overrides:
  - risk: RSK-FAIR-01
    system: hire-rank              # required for system-level risks, omitted for org-level risks
    inherent: { likelihood: 4, impact: 4 }   # optional
    residual: { likelihood: 3, impact: 4 }   # optional; at least one of inherent/residual is required
    decision: mitigate             # optional: mitigate|accept|transfer|avoid
    reason: Training data is 80% one gender; bias testing is partial in practice, not in name.
    reviewer: DS
    date: 2026-10-02
```

Rules:
- `reason`, `reviewer` and `date` are required. Scores are integers 1–5. A partial pair (only likelihood) is allowed,
  and the missing value is taken from the engine.
- **Effective score** = the reviewer's residual if given, otherwise the engine residual. Appetite check, treatment
  proposal and roadmap bucket use the effective score. Real GRC practice: the accountable human decides,
  and the tool shows its working.
- An override for a risk the engine **did not trigger** is kept as a **reviewer-added risk**. It appears in the register
  with engine columns blank and is listed under "Catalogue trigger gaps" (a sign that the scenario's trigger may be too narrow).
- An override that points to an unknown risk ID, or to a system ID not in the file → validation error.
- **RSK-LEGAL-00 (prohibited practice) cannot be overridden downward.** Validation rejects a lower score.
  `decision` may only be `avoid`.
- `decision` is recorded in the register. The engine never sets it.
- **Disagreement** = the effective band differs from the engine band, or |reviewer score − engine score| ≥ 5.
  Every disagreement is listed on the Review checklist page and in the "Disagreements" sheet, with both scores,
  the reason, and the modifiers/mitigations the engine used.
- Traced: `TraceEntry { step: risk_override, subject: <risk+system>, result: engine→reviewer, facts_used: {reason} }`.

## 6. Outputs
Risk register (XLSX sheet + HTML): ID, title, level, system, category, inherent L/I/score/band,
modifiers applied (with reasons), mitigations with status and credit, residual L/I/score/band,
**reviewer inherent/residual L/I/score/band, effective score/band, decision, reviewer reason, reviewer, date, disagreement flag**,
above appetite (effective), proposed treatment, owner, target residual, linked framework references, and the trace.
Heat map: three 5×5 grids (inherent, engine residual, effective residual) with counts. Click through to the risks.
"Disagreements" sheet and HTML section: only the risks where engine and reviewer differ, sorted by size of difference.

## 7. Unit-test cases (must exist in Core.Tests)
- Modifiers clamp at 5 and at 1.
- Partial + partial on the same dimension with `by: 1` → credit 1.0 → reduction 1.
- Reduction cap of 3 holds even with 5 implemented controls.
- The prohibited override ignores all mitigations.
- The appetite thresholds at exactly 5, 10 and 15 are inclusive.
- An override changes the effective score but leaves the engine score unchanged.
- An override with only likelihood takes impact from the engine.
- A residual override below appetite removes the risk from the treatment plan. A residual override above appetite adds it.
- An override for a non-triggered risk becomes a reviewer-added risk and appears under catalogue trigger gaps.
- Unknown risk ID, unknown system ID, missing reason, score 0 or 6 → validation errors.
- Lowering RSK-LEGAL-00, or a decision other than avoid on it → validation error.
- Disagreement flag: band change → true; same band and difference < 5 → false; difference exactly 5 → true.
