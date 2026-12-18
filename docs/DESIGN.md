# Design: PeritumAI Policy

Same family as Peritum Protect: same tokens, sidebar, type, shapes, icon style and honest wording.
Someone who uses Protect should feel at home immediately. Source of truth for Protect's look:
`../Peritum Protect/peritum-protect/src/Peritum.Protect.App/Themes/` and its `UI_PROMPT.md`.
Visual mockup: `docs/design/mockup.html` (open in a browser and toggle light/dark).

Applies to three surfaces, all sharing one token set:
1. **Desktop app** (WPF, milestone M10): the main way to use the tool.
2. **HTML study report** (M8): same look in CSS, opens offline.
3. **DOCX and XLSX** outputs (M8): calmer, print-friendly version of the brand.

## 1. Tokens (copied from Protect, unchanged)
Brand: `BrandNavy #071329`, `BrandNavyDeep #030712`, `BrandNavyRaised #0B1236`, `BrandCyan #22D3EE`,
`BrandPurple #A78BFA`, `BrandGradient #22D3EE → #A78BFA` (icon, focus ring, active nav marker; never behind body text).

| Token | Light | Dark |
|---|---|---|
| Bg | #F6F7FB | #030712 |
| Card | #FFFFFF | #0B1236 |
| SurfaceAlt | #F0F2F8 | #111A44 |
| Line | #DCE1EC | #1E2A55 |
| Fg | #0B1236 | #E6F1FF |
| Muted | #4B5A73 | #9FB3D1 |
| Accent / AccentHover | #6D28D9 / #5B21B6 | #A78BFA / #C4B5FD |
| AccentSoft / OnAccent | #EDE9FE / #FFFFFF | #1F1A4D / #0B1236 |
| Secondary | #0E7490 | #22D3EE |
| Success / ClearSurface | #15803D / #DCFCE7 | #4ADE80 / #0C2E1A |
| Warning / WarningSurface | #B45309 / #FEF3C7 | #FBBF24 / #3A2A0A |
| Danger / HighSurface | #B91C1C / #FEE2E2 | #F87171 / #3F1515 |
| Neutral / NeutralSurface | #4B5563 / #F3F4F6 | #D1D5DB / #111A44 |

Sidebar is BrandNavy in both themes (text #E6F1FF, muted #9FB3D1).
Type: Segoe UI Variable (fallback Segoe UI). 28 page title, 20 section, 15 row title, 13 body, 12 caption.
IDs, article references and hashes use Cascadia Mono (fallback Consolas). Wordmark: Bahnschrift SemiBold.
Shape: radius 8 cards, 6 buttons/chips. Spacing 4/8/12/16/24/32. 1px Line borders, no heavy shadows.
Icons: Segoe Fluent Icons (fallback Segoe MDL2 Assets). No emoji, no icon packs.
Themes: System (default) / Light / Dark, dark title bar, high-contrast support, per-monitor DPI.
**In code:** copy Protect's `Themes/` folder (Tokens, Light, Dark, HighContrast, Controls, Contrast.cs) into
`Peritum.Policy.App/Themes/` and keep it in sync. Do not invent new colours.

## 2. Status language (chips always have text + icon, never colour alone)

| Meaning | Chip text | Colour pair | Fluent icon |
|---|---|---|---|
| EU AI Act: prohibited | Prohibited | Danger on HighSurface | Blocked (E733) |
| High-risk | High-risk | Warning on WarningSurface | Warning (E7BA) |
| Limited / transparency | Transparency | Secondary on SurfaceAlt | Info (E946) |
| Minimal | Minimal | Neutral on NeutralSurface | Accept (E8FB) |
| Out of scope / not applicable | Not applicable | Neutral on NeutralSurface | Remove (E738) |
| Needs your review | Needs review | Accent on AccentSoft | Contact info / Help (E897) |
| Framework mandatory / voluntary | Applies / Chosen | Accent on AccentSoft / Neutral | Library (E8F1) |
| Control met / partial / gap | Met / Partial / Gap | Success / Warning / Danger | Accept / CircleHalfFull / Cancel (E711) |
| Risk band Critical / High / Medium / Low | Critical / High / Medium / Low | Danger / Warning / Secondary / Success | Same shapes, text always shown |
| Content status draft / reviewed / approved | Draft / Reviewed / Approved | Neutral / Secondary / Success | Edit / View / Completed |
| verify flag | Verify source | Warning on WarningSurface | Flag (E7C1) |
| Engine vs reviewer disagreement | You differ | Accent on AccentSoft | Switch (E8AB) |

Glyph codes are a starting point. Confirm each in Segoe Fluent Icons and fix in `UI_COPY.md`.

## 3. Wording rules (mandatory, same spirit as Protect)
The promise is honesty: the tool never claims more than the rules and content support.

**Never use** in UI or outputs: "Compliant", "Compliance guaranteed", "Certified", "Audit-ready", "Approved by",
"Legal advice", "AI-powered", "Smart", "Guaranteed", "100%", "Safe" as a verdict.

| Situation | Text |
|---|---|
| Tagline | "Facts in. Policy out." |
| Positioning line | "It writes AI policy. It doesn't use AI to do it." |
| Privacy line | "No cloud. No account. Nothing leaves this PC." |
| Disclaimer (every output, Help, footer) | "A starting point for your own review. Not legal advice." |
| Classification decided | "High-risk under Art. 6(2) and Annex III, point 4." plus "Why?" link to the trace |
| Classification uncertain | "Needs your review: {reason}." Never shown as decided. |
| Framework applies | "Applies because {reason}." / "Doesn't apply because {reason}." |
| Content not reviewed | "Draft content. Check against the source before relying on it." |
| Gap summary | "{met} met, {partial} partial, {gap} gaps out of {total} controls." |
| Nothing above appetite | "No risks above your appetite with the current answers." (never "no risk") |

A unit test scans every resource string and template for the "never use" words.

## 4. Desktop app layout (M10)
Main window min 900×600, default 1180×760.

```
┌────────────────────┬──────────────────────────────────────────────────────┐
│ [icon] PeritumAI   │  Page title                           [Run] [Export ▾]│
│        Policy      │  Company: Testbed Industries Ltd · as of 2026-10-01    │
│ Facts in. Policy out.│ ───────────────────────────────────────────────────│
│                    │                                                      │
│  Companies         │  page content                                        │
│  ─ Testbed (open)  │                                                      │
│    Overview        │                                                      │
│    AI systems      │                                                      │
│    Frameworks      │                                                      │
│    Policies        │                                                      │
│    Controls & gaps │                                                      │
│    Risks           │                                                      │
│    Review          │                                                      │
│  Library           │                                                      │
│  Settings          │                                                      │
│  Help              │                                                      │
│ ───────────────── │                                                      │
│ ● Content pack 0.1.0│                                                     │
│   332 draft · 48 to verify                                                │
└────────────────────┴──────────────────────────────────────────────────────┘
```
- Sidebar 240 px (Protect is 220; the company sub-nav needs the extra width), collapsible to icons under 1000 px.
  Active item: BrandGradient bar on the left + raised background, exactly as Protect.
- Sidebar bottom (replaces Protect's "Protection on"): content pack version and review progress.
  Click → Library › Review queue.
- Page header: page title, a one-line context row (company, as-of date, pack version) and actions on the right.

## 5. Screens

### 5.1 Companies (home)
Card list of company files in the workspace folder: name, country flag text (e.g. "IE"), number of AI systems,
last run date, chips for "1 prohibited", "1 high-risk", "2 need review". Buttons: **New company** (copies
`_template.yaml`), **Open**, **Duplicate**, **Show in folder**. Empty state: "No companies yet. Start from the template."

### 5.2 Company editor (tabs: Profile · AI systems · Controls · Risk overrides)
- Form over the YAML file. Every field has a one-line help text and the allowed values as a dropdown or chips.
- AI systems: list on the left, the selected system's form on the right, grouped as *Basics*, *EU AI Act facts*,
  *Data*, *Oversight*. Unknown/"I don't know" is allowed where the schema allows it, and becomes needs_review.
- Controls: table grouped by domain, a three-state segmented control (None / Partial / Implemented) per row,
  bulk set per domain.
- Risk overrides: list with the engine score shown read-only next to your score fields and the reason box (required).
- Validation errors show inline and in a bar at the top: "3 things to fix before running." **Run** is disabled
  with that reason until they are fixed. Sticky Save bar appears only when there are changes (as in Protect).

### 5.3 Overview (after Run)
Summary cards in a 2×3 grid: *AI systems by tier* (stacked chip counts), *Frameworks that apply*,
*Obligations in force / upcoming*, *Control coverage* (met/partial/gap bar), *Risks above appetite*,
*Needs your review* (count, link). Under it: "What to do first": the top 5 roadmap items (30-day bucket).
Footer: disclaimer, pack version + hash, as-of date.

### 5.4 AI systems
Rows like Protect's result categories: Fluent icon in a tinted square, system name, one-line purpose,
role ("Provider and deployer"), and the tier chip on the right. Row expands to: the reasons in plain sentences,
transparency duties, the obligations list with in-force/upcoming chips, and **"Why?"**, which opens the trace as a
numbered list (rule → facts used → result).

### 5.5 Frameworks
One row per framework: name, type chip (Law / Standard / Framework), Applies / Chosen / Doesn't apply chip, reason,
coverage bar. Expanding a row shows requirements with mapping status and content-status chips.

### 5.6 Policies
Left: list of generated policies with clause counts. Right: the rendered policy as a reading view. Hovering a
clause shows its controls and sources. Each clause shows a small Draft/Reviewed badge.
Buttons: **Open DOCX**, **Show in folder**.

### 5.7 Controls & gaps
Filterable table (framework, domain, status). Columns: ID (mono), title, status chip, frameworks covered,
evidence count. Row detail: objective, test procedure, evidence list, mapped requirements.

### 5.8 Risks
Top: two 5×5 heat maps side by side (Engine residual, Effective), cells with counts, clickable.
Below: the risk register as rows with inherent → residual → effective scores, band chips, "You differ" chip,
proposed treatment. Row detail: modifiers with reasons, mitigations with status and credit, your override and reason.

### 5.9 Review
The study screen. Three tabs: **Needs review** (engine judgment calls), **Verify sources** (verify-flagged content used
in this run), **You differ** (engine vs reviewer). Each item links to the trace and the content file.

### 5.10 Library (content browser, not tied to a company)
Tabs: Frameworks · Controls · Crosswalk · Risk catalogue · Review queue. The crosswalk is a three-column picker:
requirement → controls → other frameworks' requirements. The review queue lets you mark an item Reviewed with your initials
(writes `status`, `reviewed_by`, `reviewed_on` to the YAML; the only place the app edits content).

### 5.11 Settings
Cards: **Workspace** (companies folder, output folder), **Defaults** (as-of date: today or fixed, reviewer initials),
**Outputs** (formats: DOCX, XLSX, HTML, JSON, Markdown), **Appearance** (System/Light/Dark), **Content** (pack path,
open content folder, run validate).

### 5.12 Help / About
What it does and does not do (honest list: no legal advice, only knows its content, scores are relative, it trusts
your control statuses), tagline, positioning line, privacy line, disclaimer, version, "peritumai.com" link (opens only on click).

## 6. Icon (decided 2026-10-01: "Policy pack")
A rounded-square tile in the Protect gradient (#22D3EE → #8B5CF6, with gloss), with two stacked white pages: the front
page has a folded corner, two grey text lines and a navy bar that echoes Protect's redaction bar. No shield: the different
outline keeps the two apps distinct on the taskbar while the colours keep them related.
Alternatives considered: `docs/design/icon-ideas.html`.

| File | Use |
|---|---|
| `docs/design/icon.svg` | App icon at 32 px and larger, sidebar wordmark, Help, report header |
| `docs/design/icon-small.svg` | 16, 20, 24 px (bigger shapes, no text lines) |

Produce `PeritumAIPolicy.ico` (16, 20, 24 from the small SVG; 32, 40, 48, 64, 256 from the full SVG) and a 512 px PNG,
offline, the same way Protect did. Use as-is; colour changes only if a contrast test fails.

## 7. HTML study report (M8)
- Same tokens as CSS custom properties on `:root`, dark theme under `prefers-color-scheme: dark` plus a manual toggle.
- Same structure as the app: navy sidebar with the page list, page header with company / as-of / pack, chips as in §2.
- One CSS file, no external fonts or CDNs (offline): `font-family: "Segoe UI Variable", "Segoe UI", system-ui, sans-serif`.
- Print stylesheet: hide the sidebar, black on white, chips keep their text.

## 8. DOCX and XLSX (M8)
**DOCX** (policies): Calibri 11 body, headings in Fg navy #0B1236 (H1 20, H2 14, H3 12), a 2pt Accent #6D28D9 rule under the
title, document-control table (Owner, Version, Effective date, Review cycle, Status, Content pack) with SurfaceAlt
header fill. Header: company name left, policy ID right, Muted 9pt. Footer: disclaimer + pack version/hash + page X of Y.
Calibri because the files go to clients who may not have Segoe UI or Aptos.
**XLSX** (registers): header row BrandNavy #071329 fill, white bold text, frozen, autofilter. Band/status cells use the
light-theme pairs from §2 (e.g. Critical = #B91C1C on #FEE2E2). IDs in Consolas. Column widths set, wrap on long text.

## 9. Accessibility (same bar as Protect)
WCAG AA contrast test over all used token pairs (reuse Protect's `Contrast.cs`). Full keyboard use, visible focus ring,
AutomationProperties on every control, live region on run summaries, nothing clips at 150% text scale, never colour alone.
