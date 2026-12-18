# Decisions

- **D1 Stack:** .NET 10, same toolchain as Peritum Protect. Core logic is platform-neutral (`net10.0`), so the UI can change later.
- **D2 No runtime AI:** rules + curated content only. AI may draft content during development, and it stays `status: draft` until a human reviews it.
- **D3 Hub-and-spoke:** one Peritum control library (`PAI-*`) mapped to every framework.
- **D4 UI v1 = static HTML study report** (offline, file://). The WPF shell is optional (M10).
- **D5 Markdown subset for clause text,** parsed to an AST and rendered to HTML and DOCX by our own renderers. Anything outside the subset fails validation.
- **D6 No PDF library in v1.** Use Word's print to PDF. Revisit licences before distribution (QuestPDF has a revenue-limited licence).
- **D7 Copyrighted standards (ISO, SOC 2, PCI):** ID + own-words summary of 25 words or fewer only.
- **D8 Uncertain law (dates, thresholds, amendments):** `verify: true` in content. Judgment calls → `needs_review` in the engine.
- **D9 Location:** `DSPeritum/peritum-policy/`, separate from `PeritumAI/`, which holds only the intel summary.
- **D11 One test company only:** `c00-testbed` is the engine fixture. The owner writes the study companies themselves.
- **D12 Product name shown to users: "PeritumAI Policy".** Folder and code names (`peritum-policy`, `Peritum.Policy.*`, `peritum` CLI) stay as they are.
- **D13 Look: same family as Peritum Protect** (docs/DESIGN.md). Icon "Policy pack" (gradient tile + stacked pages), not a shield.
- **D10 Licence of app/content:** undecided. Keep content private until reviewed. Record each source's licence in `framework.yaml`.
