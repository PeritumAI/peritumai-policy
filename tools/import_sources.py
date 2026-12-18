"""Import official law texts into content/sources/ (backlog B2).

Build-time only: this is the one place that uses the network. The app and the tests read the stored files offline.
Standard library only. Usage (from the repo root):

    python tools/import_sources.py            # download and import every source below
    python tools/import_sources.py euaia      # one source
    python tools/import_sources.py --cache DIR  # read/write raw downloads in DIR (default: a temp folder)

Each source becomes content/sources/<framework>/source.yaml (where it came from, licence, attribution)
and content/sources/<framework>/units.json (articles, paragraphs, points, annexes, recitals, in document order).
"""

import argparse
import datetime
import hashlib
import html
import json
import os
import re
import sys
import tempfile
import urllib.request
from html.parser import HTMLParser

EU_ENDPOINT = "http://publications.europa.eu/resource/celex/{celex}"
EU_ATTRIBUTION = "© European Union, https://eur-lex.europa.eu. Reuse authorised under Commission Decision 2011/833/EU. Only the version published in the Official Journal of the European Union is authentic."
EU_CONSOLIDATED_NOTE = "Consolidated text: a documentation tool of the Publications Office with no legal effect. The EU institutions do not assume any liability for its contents. Only the Official Journal texts are authentic."

SOURCES = {
    "euaia": {
        "celex": "02024R1689-20260727",
        "title": "Regulation (EU) 2024/1689 (Artificial Intelligence Act), consolidated text as of 27 July 2026",
        "edition": "Consolidated version 2026-07-27 (includes Regulation (EU) 2026/1744)",
        "official_url": "https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX:02024R1689-20260727",
        "consolidated": True,
    },
    "gdpr": {
        "celex": "32016R0679",
        "title": "Regulation (EU) 2016/679 (General Data Protection Regulation)",
        "edition": "Official Journal L 119, 4.5.2016",
        "official_url": "https://eur-lex.europa.eu/eli/reg/2016/679/oj",
        "consolidated": False,
    },
    "nis2": {
        "celex": "32022L2555",
        "title": "Directive (EU) 2022/2555 (NIS2 Directive)",
        "edition": "Official Journal L 333, 27.12.2022",
        "official_url": "https://eur-lex.europa.eu/eli/dir/2022/2555/oj",
        "consolidated": False,
    },
    "dora": {
        "celex": "32022R2554",
        "title": "Regulation (EU) 2022/2554 (Digital Operational Resilience Act)",
        "edition": "Official Journal L 333, 27.12.2022",
        "official_url": "https://eur-lex.europa.eu/eli/reg/2022/2554/oj",
        "consolidated": False,
    },
}

ROMAN = {"i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x", "xi", "xii", "xiii", "xiv", "xv"}
BLOCK_TAGS = {"p", "div", "td", "tr", "table", "tbody", "li", "ul", "ol", "h1", "h2", "h3", "h4"}
VOID = {"br", "img", "col", "hr", "meta", "link", "input"}


# ---------------------------------------------------------------- tiny DOM

class Node:
    __slots__ = ("tag", "attrs", "children", "parent")

    def __init__(self, tag, attrs, parent):
        self.tag = tag
        self.attrs = dict(attrs)
        self.children = []
        self.parent = parent

    def cls(self):
        return self.attrs.get("class", "") or ""

    def text(self):
        out = []
        for child in self.children:
            out.append(child if isinstance(child, str) else child.text())
        return "".join(out)


class Builder(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.root = Node("#root", {}, None)
        self.cur = self.root

    def handle_starttag(self, tag, attrs):
        node = Node(tag, attrs, self.cur)
        self.cur.children.append(node)
        if tag not in VOID:
            self.cur = node

    def handle_startendtag(self, tag, attrs):
        self.cur.children.append(Node(tag, attrs, self.cur))

    def handle_endtag(self, tag):
        node = self.cur
        while node is not None and node.tag != tag:
            node = node.parent
        if node is not None and node.parent is not None:
            self.cur = node.parent

    def handle_data(self, data):
        self.cur.children.append(data)


def parse(raw):
    builder = Builder()
    builder.feed(raw)
    return builder.root


def walk(node):
    yield node
    for child in node.children:
        if isinstance(child, Node):
            yield from walk(child)


def clean(text):
    return re.sub(r"\s+", " ", html.unescape(text).replace(" ", " ")).strip()


# ---------------------------------------------------------------- blocks

def is_note(node):
    return "oj-note" in node.cls() or "oj-super" in node.cls() or "modref" in node.cls() or node.tag in ("sup",)


def row_cells(node):
    """A table row or a grid list row: one block made of its cells, e.g. "(a)" + "text"."""
    cells = []
    for child in node.children:
        if not isinstance(child, Node):
            continue
        if child.tag == "td" or "grid-list-column" in child.cls():
            cells.append(child)
    return cells


def blocks(node, out):
    """Flatten an element into text blocks in reading order."""
    if is_note(node):
        return
    if node.tag == "tr" or "grid-container" in node.cls():
        cells = row_cells(node)
        if len(cells) >= 2:
            label = clean(text_of(cells[0]))
            rest = []
            for cell in cells[1:]:
                sub = []
                blocks(cell, sub)
                rest.extend(sub)
            if rest:
                out.append(f"{label} {rest[0]}".strip())
                out.extend(rest[1:])
            elif label:
                out.append(label)
            return
    # consolidated paragraph: <div class="norm"><span class="no-parag">1. </span><div class="norm inline-element">...</div>...</div>
    kids = [c for c in node.children if isinstance(c, Node)]
    if node.tag == "div" and kids and kids[0].tag == "span" and "no-parag" in kids[0].cls():
        label = clean(text_of(kids[0]))
        sub = []
        for child in kids[1:]:
            blocks(child, sub)
        if sub:
            out.append(f"{label} {sub[0]}".strip())
            out.extend(sub[1:])
        else:
            out.append(label)
        return
    has_block_child = any(isinstance(c, Node) and (c.tag in BLOCK_TAGS) for c in node.children)
    if node.tag in ("p",) or (node.tag in BLOCK_TAGS and not has_block_child):
        text = clean(text_of(node))
        if text:
            out.append(text)
        return
    # mixed content: inline text before/after block children
    pending = []
    for child in node.children:
        if isinstance(child, str):
            pending.append(child)
        elif child.tag in BLOCK_TAGS or "grid-container" in child.cls():
            flushed = clean("".join(pending))
            if flushed:
                out.append(flushed)
            pending = []
            blocks(child, out)
        elif not is_note(child):
            pending.append(text_of(child))
    flushed = clean("".join(pending))
    if flushed:
        out.append(flushed)


def text_of(node):
    parts = []
    for child in node.children:
        if isinstance(child, str):
            parts.append(child)
        elif not is_note(child):
            parts.append(text_of(child))
    return "".join(parts)


# ---------------------------------------------------------------- units

PARA = re.compile(r"^(\d+)\.\s+(.*)$", re.S)
POINT = re.compile(r"^\(([a-z]+|\d+)\)\s*(.*)$", re.S)


def next_letter(letter):
    return chr(ord(letter) + 1) if letter and len(letter) == 1 else None


def article_units(number, heading, body_blocks):
    units = []
    art_id = f"art-{number}"
    full = []
    para = None
    letter = None
    para_text = {}
    point_text = {}
    order = []

    for block in body_blocks:
        full.append(block)
        m = PARA.match(block)
        if m and m.group(1) in para_text:
            # A repeated number is quoted text inside the article (an amending article quoting another act's paragraphs).
            m = None
            if para is not None:
                para_text[para].append(block)
            if letter is not None and (para, letter) in point_text:
                point_text[(para, letter)].append(block)
            continue
        if m:
            para = m.group(1)
            letter = None
            para_text[para] = [block]
            order.append(("p", para, None))
            continue
        p = POINT.match(block)
        if p:
            token = p.group(1)
            if token.isdigit():
                # numbered definition points, e.g. Article 3 or GDPR Article 4: (1), (2), ...
                key = (para, token)
                point_text[key] = [block]
                order.append(("d", para, token))
                if para is not None:
                    para_text[para].append(block)
                letter = None
                continue
            is_roman_sub = token in ROMAN and letter is not None and token != next_letter(letter)
            if is_roman_sub:
                point_text[(para, letter)].append(block)
                if para is not None:
                    para_text[para].append(block)
                continue
            letter = token
            key = (para, letter)
            if para is not None:
                para_text[para].append(block)
            if key in point_text:
                # A second list inside the same paragraph reuses the letters (e.g. a later subparagraph's own (a), (b)).
                # The first list owns the unit ids; the second list stays in the paragraph text only.
                letter = None
                continue
            point_text[key] = [block]
            order.append(("l", para, letter))
            continue
        # plain block: continuation of the current point or paragraph
        if letter is not None and (para, letter) in point_text:
            point_text[(para, letter)].append(block)
        if para is not None:
            para_text[para].append(block)

    units.append({"id": art_id, "kind": "article", "number": number, "heading": heading,
                  "text": "\n".join(full)})
    for kind, p, token in order:
        if kind == "p":
            units.append({"id": f"{art_id}-{p}", "kind": "paragraph", "number": p, "parent": art_id,
                          "heading": heading, "text": "\n".join(para_text[p])})
        else:
            parent = f"{art_id}-{p}" if p is not None else art_id
            unit = {"id": f"{parent}-{token}", "kind": "point", "number": token, "parent": parent,
                    "heading": heading, "text": "\n".join(point_text[(p, token)])}
            # The paragraph's opening words ("Personal data shall be:") give a point its meaning.
            opening = para_text[p][0] if p is not None and para_text.get(p) else (full[0] if full else "")
            if opening and not POINT.match(opening):
                unit["lead"] = opening
            units.append(unit)
    # Amending articles can quote another act's numbering, so two units may want the same id. The first keeps it;
    # the other's words are still in the article text.
    unique, seen = [], set()
    for unit in units:
        if unit["id"] not in seen:
            seen.add(unit["id"])
            unique.append(unit)
    return unique


def roman_lower(text):
    return text.strip().lower()


def eu_units(raw):
    root = parse(raw)
    units = []
    seen = set()
    for node in walk(root):
        node_id = node.attrs.get("id", "")
        m = re.fullmatch(r"art_(\d+[a-z]?)", node_id)
        if m:
            number = m.group(1)
            if number in seen:
                continue
            seen.add(number)
            heading = ""
            body = []
            for child in node.children:
                if not isinstance(child, Node):
                    continue
                cid = child.attrs.get("id", "")
                cls = child.cls()
                if cid.endswith(".tit_1") or "eli-title" in cls:
                    heading = clean(text_of(child))
                    continue
                if "oj-ti-art" in cls or "title-article-norm" in cls:
                    continue
                blocks(child, body)
            units.extend(article_units(number, heading, body))
            continue
        a = re.fullmatch(r"anx_([IVXLC]+)", node_id)
        if a:
            body = []
            blocks(node, body)
            if body:
                units.append({"id": f"annex-{roman_lower(a.group(1))}", "kind": "annex", "number": a.group(1),
                              "heading": body[1] if len(body) > 1 else "", "text": "\n".join(body)})
            continue
        r = re.fullmatch(r"rct_(\d+)", node_id)
        if r:
            body = []
            blocks(node, body)
            text = "\n".join(body)
            text = re.sub(r"^\(\d+\)\s*", "", text)
            if text:
                units.append({"id": f"recital-{r.group(1)}", "kind": "recital", "number": r.group(1), "text": text})
    return units


# ---------------------------------------------------------------- NIST

NIST_ATTRIBUTION = ("National Institute of Standards and Technology (NIST), {doc}. A work of the United States federal "
                    "government: not subject to copyright protection in the United States (17 U.S.C. 105). Source: {url}")
LIGATURES = {"ﬁ": "fi", "ﬂ": "fl", "ﬀ": "ff", "ﬃ": "ffi", "ﬄ": "ffl"}

NIST_SOURCES = {
    "nist-csf-2": {
        "kind": "cprt",
        "title": "NIST Cybersecurity Framework (CSF) 2.0 (NIST CSWP 29)",
        "edition": "CSF 2.0, February 26, 2024 (NIST CPRT export)",
        "official_url": "https://doi.org/10.6028/NIST.CSWP.29",
        "download_url": "https://csrc.nist.gov/extensions/nudp/services/json/nudp/framework/version/csf_2_0_0/export/json?element=all",
        "doc": "The NIST Cybersecurity Framework (CSF) 2.0, NIST CSWP 29",
        "file": "csf_2_0_0.json",
    },
    "nist-ai-rmf": {
        "kind": "ai-rmf-pdf",
        "title": "NIST AI 100-1, Artificial Intelligence Risk Management Framework (AI RMF 1.0)",
        "edition": "AI RMF 1.0, January 2023 (Tables 1-4, subcategories)",
        "official_url": "https://doi.org/10.6028/NIST.AI.100-1",
        "download_url": "https://nvlpubs.nist.gov/nistpubs/ai/NIST.AI.100-1.pdf",
        "doc": "NIST AI 100-1, Artificial Intelligence Risk Management Framework (AI RMF 1.0)",
        "file": "NIST.AI.100-1.pdf",
    },
    "nist-ai-600-1": {
        "kind": "ai-600-pdf",
        "title": "NIST AI 600-1, Artificial Intelligence Risk Management Framework: Generative Artificial Intelligence Profile",
        "edition": "NIST AI 600-1, July 2024 (Section 2, the 12 GAI risks)",
        "official_url": "https://doi.org/10.6028/NIST.AI.600-1",
        "download_url": "https://nvlpubs.nist.gov/nistpubs/ai/NIST.AI.600-1.pdf",
        "doc": "NIST AI 600-1, Generative Artificial Intelligence Profile",
        "file": "NIST.AI.600-1.pdf",
    },
}

# NIST AI 600-1 Section 2 numbers -> requirement ids used in content/frameworks/nist-ai-600-1.
AI600_IDS = {
    1: "cbrn-information-or-capabilities", 2: "confabulation", 3: "dangerous-violent-or-hateful-content",
    4: "data-privacy", 5: "environmental-impacts", 6: "harmful-bias-homogenization", 7: "human-ai-configuration",
    8: "information-integrity", 9: "information-security", 10: "intellectual-property",
    11: "obscene-degrading-or-abusive-content", 12: "value-chain-and-component-integration",
}


def pdf_text(path, layout):
    import subprocess
    args = ["pdftotext", "-enc", "UTF-8"] + (["-layout"] if layout else []) + [path, "-"]
    text = subprocess.run(args, check=True, capture_output=True).stdout.decode("utf-8")
    for bad, good in LIGATURES.items():
        text = text.replace(bad, good)
    return text


def cprt_units(raw):
    data = json.loads(raw.decode("utf-8"))["response"]["elements"]
    elements = data["elements"]
    # CSF 1.1 elements that 2.0 withdrew each have a "withdraw_reason" element named WR-<id>.
    gone = {e["element_identifier"][3:] for e in elements if e["element_type"] == "withdraw_reason"}
    parent = {}
    for r in data["relationships"]:
        if r["relationship_identifier"] == "projection":
            parent[r["dest_element_identifier"]] = r["source_element_identifier"]
    kinds = {"function": "function", "category": "category", "subcategory": "subcategory", "implementation_example": "example"}
    units = []
    for e in elements:
        kind = kinds.get(e["element_type"])
        ident = e["element_identifier"]
        if kind is None or ident in gone or (kind != "function" and ident not in parent):
            continue
        unit = {"id": ident, "kind": kind, "number": ident, "text": e["text"].strip()}
        if e.get("title") and kind in ("function", "category"):
            unit["heading"] = e["title"].strip()
        if ident in parent:
            unit["parent"] = parent[ident]
        units.append(unit)
    order = {"function": 0, "category": 1, "subcategory": 2, "example": 3}
    units.sort(key=lambda u: (u["id"].split(".")[0], u["id"], order[u["kind"]]))
    return units


def ai_rmf_units(path):
    import collections
    text = pdf_text(path, layout=True)
    words = collections.Counter(re.findall(r"[A-Za-z]+(?:-[A-Za-z]+)*", text.replace("-\n", "")))
    ident = re.compile(r"(GOVERN|MAP|MEASURE|MANAGE) (\d+\.\d+):")
    stop = re.compile(r"^\s*(Continued on next page|Page \d+|NIST AI 100-1|Table \d|Categories\s+Subcategories)")
    items, cur, col = {}, None, None
    for line in text.split("\n"):
        if stop.match(line):
            cur = None
            continue
        m = ident.search(line)
        if m:
            col = m.start()
            key = f"{m.group(1)}-{m.group(2)}"
            if key in items:
                cur = None
                continue
            items[key] = [line[m.end():].strip()]
            cur = key
            continue
        if cur and not line.strip():
            cur = None
            continue
        # The right-hand column starts at the subcategory's indent; the left column (category text) may sit beside it.
        if cur and len(line) > col and line[col - 1] == " " and line[col] != " ":
            items[cur].append(line[col:].strip())

    def join(parts):
        out = parts[0]
        for part in parts[1:]:
            if out.endswith("-"):
                stem = out.rsplit(" ", 1)[-1][:-1]
                nxt = part.split(" ", 1)[0]
                hyphenated = f"{stem}-{nxt}".strip(".,;:")
                joined = (stem + nxt).strip(".,;:")
                out = out + part if words[hyphenated] > 0 and words[joined] == 0 else out[:-1] + part
            else:
                out = out + " " + part
        return re.sub(r"\s+", " ", out).strip()

    units = []
    for key, parts in items.items():
        function = key.split("-")[0]
        units.append({"id": key, "kind": "subcategory", "number": f"{function} {key.split('-')[1]}",
                      "parent": f"{function}-{key.split('-')[1].split('.')[0]}", "text": join(parts)})
    return units


def ai600_units(path):
    text = pdf_text(path, layout=False)
    start = text.index("1. CBRN Information or Capabilities:")
    lines = text[start:].split("\n")
    item = re.compile(r"^(\d{1,2})\. ([^:]+): (.*)$")
    footnote = re.compile(r"^\d{1,2} [A-Z“\"]")
    risks, cur = {}, None
    for line in lines:
        s = line.strip()
        m = item.match(s)
        if m and int(m.group(1)) == (cur or 0) + 1:
            cur = int(m.group(1))
            risks[cur] = [m.group(2), m.group(3)]
            if cur == 12 and s.endswith("."):
                break
            continue
        if cur is None or not s or re.fullmatch(r"\d+", s) or footnote.match(s):
            continue
        if cur == 12 and risks[12][1].endswith("."):
            break
        risks[cur][1] += " " + s
    units = []
    for number, (title, definition) in sorted(risks.items()):
        definition = re.sub(r"(?<=[a-z.)”])\d{1,2}(?=\s|$)", "", definition)
        units.append({"id": AI600_IDS[number], "kind": "risk", "number": str(number), "heading": title,
                      "text": f"{title}: {re.sub(r'\s+', ' ', definition).strip()}"})
    return units


def import_nist(repo, fw, spec, cache, retrieved):
    raw = fetch(spec["download_url"], "application/json" if spec["kind"] == "cprt" else "application/pdf", cache, spec["file"])
    if spec["kind"] == "cprt":
        units = cprt_units(raw)
    elif spec["kind"] == "ai-rmf-pdf":
        units = ai_rmf_units(os.path.join(cache, spec["file"]))
    else:
        units = ai600_units(os.path.join(cache, spec["file"]))
    attribution = NIST_ATTRIBUTION.format(doc=spec["doc"], url=spec["official_url"])
    meta = dict(spec, licence="us-government-work", attribution=attribution)
    write_source(repo, fw, meta, units, raw, retrieved)
    kinds = {}
    for unit in units:
        kinds[unit["kind"]] = kinds.get(unit["kind"], 0) + 1
    print(f"{fw}: {len(units)} units {kinds}")


# ---------------------------------------------------------------- California (CCPA)

CCPA = {
    "title": "California Consumer Privacy Act (Civil Code 1798.100 et seq.) and CPPA regulations (11 CCR 7000 et seq.)",
    "edition": ("CPPA statute compilation of 2026-01-01; CPPA regulations text as approved by the Agency (cybersecurity audit, "
                "risk assessment and ADMT updates). This text still has [OAL to fill in ...] date placeholders: check effective dates "
                "in the California Code of Regulations."),
    "official_url": "https://cppa.ca.gov/regulations/",
    "documents": [
        ("https://cppa.ca.gov/pdf/20260101_ccpa_statute.pdf", "ccpa_statute.pdf", "civ"),
        ("https://cppa.ca.gov/regulations/pdf/ccpa_updates_cyber_risk_admt_appr_text.pdf", "ccpa_regs_admt.pdf", "ccr"),
    ],
    "attribution": ("California Privacy Protection Agency (cppa.ca.gov): text of the California Consumer Privacy Act as published "
                    "by the Agency, and the Agency's regulations text. Government edicts are not subject to copyright. "
                    "The official statute is the California Civil Code; the official regulations are in the California Code of Regulations."),
}
ROMAN_SET = {"i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x"}


def ccpa_units(text, prefix):
    """Sections and their nested subdivisions: (a) -> (1) -> (A) -> (i). A parent's text is its own lines followed by
    each child's full text, so every unit reads as one passage in document order."""
    heading = re.compile(r"^1798\.(\d+(?:\.\d+)?)\.\s*(.*)$") if prefix == "civ" else re.compile(r"^§\s*(\d{4})\.\s*(.*)$")
    label = re.compile(r"^\(([a-z]{1,2}|\d{1,2}|[A-Z]{1,2}|[ivx]{1,4})\)\s+(.*)$")
    skip = re.compile(r"^(Page \d+ of \d+|\* Pursuant to|CA PRIVACY PROTECTION AGENCY|TITLE 11\. LAW)")
    nodes, order, section, stack, started = {}, [], None, [], False

    def level(token, previous):
        if token.isdigit():
            return 2
        if token.isupper():
            return 3
        if token in ROMAN_SET and previous is not None and previous >= 3:
            return 4
        return 1

    for raw in text.split("\n"):
        line = raw.strip()
        if not line or skip.match(line):
            continue
        m = heading.match(line)
        if m and not line.endswith(tuple("0123456789")) and "...." not in line:
            started = True
            number = m.group(1)
            sid = f"civ-1798-{number.replace('.', '-')}" if prefix == "civ" else f"ccr-{number}"
            if sid in nodes:
                section = None
                continue
            section = {"id": sid, "kind": "section", "number": ("1798." if prefix == "civ" else "§ ") + number,
                       "heading": m.group(2).strip().rstrip("."), "own": [line], "children": []}
            nodes[sid] = section
            order.append(sid)
            stack = []
            continue
        if not started or section is None:
            continue
        lm = label.match(line)
        if lm:
            token = lm.group(1)
            lvl = level(token, stack[-1][0] if stack else None)
            while stack and stack[-1][0] >= lvl:
                stack.pop()
            parent = stack[-1][1] if stack else section
            uid = f"{parent['id']}-{token.lower()}"
            if uid in nodes:
                # Repeated numbering is quoted text: keep the words in the current passage.
                (stack[-1][1] if stack else section)["own"].append(line)
                continue
            node = {"id": uid, "kind": "subdivision", "number": token, "parent": parent["id"], "own": [line], "children": []}
            nodes[uid] = node
            order.append(uid)
            parent["children"].append(uid)
            stack.append((lvl, node))
        else:
            (stack[-1][1] if stack else section)["own"].append(line)

    def full(node_id):
        node = nodes[node_id]
        return "\n".join(node["own"] + [full(child) for child in node["children"]])

    units = []
    for node_id in order:
        node = nodes[node_id]
        unit = {"id": node_id, "kind": node["kind"], "number": node["number"], "text": full(node_id)}
        if node["kind"] == "section":
            unit["heading"] = node["heading"]
        else:
            unit["parent"] = node["parent"]
            opening = nodes[node["parent"]]["own"]
            lead = opening[0] if nodes[node["parent"]]["kind"] == "subdivision" else (opening[1] if len(opening) > 1 else None)
            if lead:
                unit["lead"] = lead
        units.append(unit)
    return units


def import_ccpa(repo, cache, retrieved):
    raws, units = b"", []
    for url, name, prefix in CCPA["documents"]:
        raw = fetch(url, "application/pdf", cache, name)
        raws += raw
        units += ccpa_units(pdf_text(os.path.join(cache, name), layout=False), prefix)
    meta = {"title": CCPA["title"], "edition": CCPA["edition"], "official_url": CCPA["official_url"],
            "download_url": " ; ".join(url for url, _, _ in CCPA["documents"]),
            "licence": "us-government-edict", "attribution": CCPA["attribution"]}
    write_source(repo, "ccpa", meta, units, raws, retrieved)
    kinds = {}
    for unit in units:
        kinds[unit["kind"]] = kinds.get(unit["kind"], 0) + 1
    print(f"ccpa: {len(units)} units {kinds}")


# ---------------------------------------------------------------- New York City (Local Law 144)

NYC = {
    "title": ("New York City Local Law 144 of 2021 (Administrative Code §§ 20-870 to 20-874) and DCWP rules on "
              "automated employment decision tools (6 RCNY §§ 5-300 to 5-304)"),
    "edition": ("Local Law No. 144 of 2021 as filed by the City Clerk (effective January 1, 2023), plus the DCWP notice of "
                "adoption of 6 RCNY §§ 5-300 to 5-304. The rules PDF is read from the importer cache and is not downloaded: "
                "rules.cityofnewyork.us blocks automated downloads."),
    "official_url": "https://legistar.council.nyc.gov/LegislationDetail.aspx?ID=4344524&GUID=B051915D-A9AC-451E-81F8-6596032FA3F9",
    "pdf_url": "https://legistar.council.nyc.gov/View.ashx?M=F&ID=10399761&GUID=F99584B7-57C8-469E-9637-46A0E780690E",
    "download_url": ("https://legistar.council.nyc.gov/View.ashx?M=F&ID=10399761&GUID=F99584B7-57C8-469E-9637-46A0E780690E"
                     " ; https://rules.cityofnewyork.us/rule/automated-employment-decision-tools-2/"),
    "file": "nyc_ll144.pdf",
    "rules_file": "nyc_dcwp_aedt_rules.pdf",
    "attribution": ("The New York City Council, Local Law No. 144 of 2021 (legistar.council.nyc.gov), and the Department of "
                    "Consumer and Worker Protection notice of adoption of 6 RCNY §§ 5-300 to 5-304 "
                    "(rules.cityofnewyork.us/rule/automated-employment-decision-tools-2/). Government edicts are not subject to "
                    "copyright. The official compilations are the New York City Administrative Code and the Rules of the City of New York."),
}


def nyc_units(text):
    body = text[text.index("§ 20-870"):text.index("§ 2. This local law takes effect")]
    body = re.sub(r"\n\s*\d+\s*\n", "\n", body)          # page numbers
    body = re.sub(r"\s+", " ", body).strip()             # the PDF wraps lines mid-sentence
    sections = re.split(r"(?=§ 20-87\d )", body)
    units = []
    for chunk in sections:
        m = re.match(r"§ 20-(87\d) ([^.]+)\. (.*)$", chunk.strip())
        if not m:
            continue
        number, heading, rest = m.groups()
        sid = f"adm-20-{number}"
        units.append({"id": sid, "kind": "section", "number": f"§ 20-{number}", "heading": heading, "text": chunk.strip()})
        if number == "870":
            for d in re.finditer(r"([A-Z][a-z]+(?: [a-z]+)*)\. (The term “[^”]+” means.*?)(?= [A-Z][a-z]+(?: [a-z]+)*\. The term|$)", rest):
                slug = re.sub(r"[^a-z]+", "-", d.group(1).lower()).strip("-")
                units.append({"id": f"{sid}-{slug}", "kind": "definition", "number": d.group(1), "parent": sid,
                              "heading": d.group(1), "text": f"{d.group(1)}. {d.group(2)}"})
            continue
        letters = re.split(r"(?:(?<=^)|(?<=[.:;] ))(?=[a-d]\. )", rest)
        for part in letters:
            lm = re.match(r"([a-d])\. (.*)$", part.strip())
            if not lm:
                continue
            letter = lm.group(1)
            lid = f"{sid}-{letter}"
            items = re.split(r"(?:(?<=[:;.] )|(?<=; and ))(?=\d\. )", lm.group(2))
            units.append({"id": lid, "kind": "subdivision", "number": letter, "parent": sid, "heading": heading, "text": part.strip()})
            opening = f"{letter}. {items[0].strip()}"
            for item in items[1:]:
                im = re.match(r"(\d)\. ", item)
                if im:
                    units.append({"id": f"{lid}-{im.group(1)}", "kind": "subdivision", "number": im.group(1), "parent": lid,
                                  "lead": opening, "text": item.strip()})
    return units


def import_nyc(repo, cache, retrieved):
    raw = fetch(NYC["pdf_url"], "application/pdf", cache, NYC["file"])
    rules_raw = read_cached(cache, NYC["rules_file"])
    units = nyc_units(pdf_text(os.path.join(cache, NYC["file"]), layout=False))
    units += rcny_units(pdf_text(os.path.join(cache, NYC["rules_file"]), layout=True))
    meta = {key: NYC[key] for key in ("title", "edition", "official_url", "download_url", "attribution")}
    meta["licence"] = "us-government-edict"
    write_source(repo, "nyc-ll144", meta, units, raw + rules_raw, retrieved)
    print(f"nyc-ll144: {len(units)} units ({sum(1 for u in units if u['id'].startswith('rcny-'))} from 6 RCNY)")


# ---------------------------------------------------------------- Colorado (SB 26-189) and NYC DCWP rules
# These PDFs are read from the importer cache. The tools do not download them.

CO_TOKEN = re.compile(r"\((?:[0-9]{1,2}|VIII|VII|VI|IV|IX|III|II|V|X|I|[a-z]|[A-Z])\)")
CO_LEAD = re.compile(r"^((?:(?:" + CO_TOKEN.pattern + r")\s*)+)(.*)$")
RCNY_ROMAN = re.compile(r"^(iii|ii|iv|ix|viii|vii|vi|v|x|i)\.\s+(.*)$")


def read_cached(cache, name):
    """Read a PDF the operator saved. Never downloads."""
    path = os.path.join(cache, name)
    if not os.path.isfile(path) or os.path.getsize(path) == 0:
        raise RuntimeError(
            f"Missing {name} in {cache}. This importer does not download that file. "
            "Save the official PDF into the cache and re-run.")
    with open(path, "rb") as fh:
        return fh.read()


def _caps(line):
    letters = [c for c in line if c.isalpha()]
    return bool(letters) and all(c.isupper() for c in letters)


def _co_lines(text):
    """Lines of the reenacted part. The second value is true when the line is indented.

    Structural markers are indented. A citation wrapped onto the next line, such as
    "(6)(a) OF THIS SECTION", starts at the left margin and is not a new subdivision.
    """
    start = text.index("6-1-1701.")
    end = text.index("SECTION 2.")
    lines = []
    for raw in text[start:end].splitlines():
        raw = raw.replace("\f", "")
        indent = len(raw) - len(raw.lstrip(" "))
        line = raw.strip()
        if not line or re.match(r"PAGE \d+-SENATE BILL 26-189$", line):
            continue
        if line.startswith("Capital letters") or line.startswith("through words") or line == "the act.":
            continue
        if set(line) <= set("_"):
            continue
        line = re.sub(r"\)(?=[A-Za-z\"])", ") ", line)
        line = re.sub(r"\s{2,}", " ", line).strip()
        if line:
            lines.append((indent >= 2, line))
    return lines


def _co_level(token, stack):
    """(1) subsection, (a) paragraph, (I) subparagraph, (A) sub-subparagraph.

    (I) is also the letter after (H) in an (A), (B), (C) list. A single capital that
    continues that list stays at the letter level.
    """
    if token.isdigit():
        return 1
    if token.islower():
        return 2
    if len(token) == 1 and token.isupper() and stack and stack[-1][0] == 4:
        prev = stack[-1][1]["number"]
        if len(prev) == 1 and prev.isupper() and ord(token) == ord(prev) + 1:
            return 4
    if token in {"I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X"}:
        return 3
    return 4


def _act_headings(text):
    """Section catchlines 6-1-1701..6-1-1709, in document order."""
    lines = []
    for raw in text.splitlines():
        line = re.sub(r"\s{2,}", " ", raw.replace("\f", " ").strip())
        if not line or re.match(r"PAGE \d+-SENATE BILL 26-189$", line):
            continue
        if line.startswith("Capital letters") or line.startswith("through words") or line == "the act.":
            continue
        if set(line) <= set("_ "):
            continue
        lines.append(line)
    headings, i = [], 0
    while i < len(lines):
        match = re.match(r"6-1-170(\d)\.\s*(.*)$", lines[i])
        if not match:
            i += 1
            continue
        parts = [match.group(2)]
        i += 1
        while i < len(lines):
            nxt = lines[i]
            if re.match(r"6-1-170\d\.", nxt) or nxt.startswith("SECTION ") or nxt.startswith("(") or _caps(nxt):
                break
            parts.append(nxt)
            i += 1
        heading = re.sub(r"\s+", " ", " ".join(parts)).strip(" .")
        headings.append((match.group(1), heading))
    return headings


def _heading_words(heading):
    return re.findall(r"[A-Za-z0-9]+", heading.lower())[:3]


def confirm_signed_scan(enrolled_text, signed_text):
    """The signed scan is OCR. Confirm the same section catchlines in the same order. Do not import it."""
    enrolled = _act_headings(enrolled_text)
    signed = _act_headings(signed_text)
    if [number for number, _ in enrolled] != [number for number, _ in signed]:
        raise RuntimeError(
            "Signed scan section order does not match the enrolled act.\n"
            f"enrolled: {enrolled}\nsigned: {signed}")
    for (number, left), (_, right) in zip(enrolled, signed):
        if _heading_words(left) != _heading_words(right):
            raise RuntimeError(
                f"Signed scan heading for 6-1-170{number} does not match the enrolled act.\n"
                f"enrolled: {left}\nsigned: {right}")
    order = "; ".join(f"6-1-170{number} {heading.split(' - ')[0]}" for number, heading in enrolled)
    print(f"co-aia: signed scan headings match the enrolled act, in this order: {order}")


def colorado_units(text):
    """C.R.S. 6-1-1701 to 6-1-1709 as printed (new law stays in capitals)."""
    nodes, order, section, stack = {}, [], None, []

    def add_sub(token, rest):
        nonlocal stack
        inner = token.strip("()")
        level = _co_level(inner, stack)
        while stack and stack[-1][0] >= level:
            stack.pop()
        parent = stack[-1][1] if stack else section
        uid = f"{parent['id']}-{inner.lower()}"
        if uid in nodes:
            raise RuntimeError(f"Duplicate Colorado unit id {uid}")
        own = f"({inner}) {rest}".strip() if rest else f"({inner})"
        node = {"id": uid, "kind": "subdivision", "number": inner, "parent": parent["id"], "own": [own], "children": []}
        nodes[uid] = node
        order.append(uid)
        parent["children"].append(uid)
        stack.append((level, node))

    for indented, line in _co_lines(text):
        section_match = re.match(r"6-1-170(\d)\.\s*(.*)$", line)
        if section_match:
            number = section_match.group(1)
            sid = f"crs-6-1-170{number}"
            heading = section_match.group(2).strip(" .")
            section = {"id": sid, "kind": "section", "number": f"6-1-170{number}", "heading": heading,
                       "own": [f"6-1-170{number}. {heading}." if heading else f"6-1-170{number}."], "children": []}
            nodes[sid] = section
            order.append(sid)
            stack = []
            continue
        if section is None:
            continue
        # A citation such as "section 8-4-101" / "(5)." is wrapped so the subsection number
        # sits alone on the next line. It is not a new subdivision.
        lead = CO_LEAD.match(line) if indented else None
        if lead:
            marks = CO_TOKEN.findall(lead.group(1))
            rest = lead.group(2).strip()
            for mark in marks[:-1]:
                add_sub(mark, "")
            add_sub(marks[-1], rest)
            continue
        if not stack and not _caps(line):
            section["heading"] = (section["heading"] + " " + line).strip(" .")
            section["own"][0] = f"{section['number']}. {section['heading']}."
            continue
        (stack[-1][1] if stack else section)["own"].append(line)

    def joined(node):
        text = ""
        for part in node["own"]:
            # A hyphen at the end of a PDF line is part of the word ("computer-" / "based").
            if text.endswith("-") and part[:1].islower():
                text += part
            else:
                text = (text + " " + part).strip()
        return re.sub(r"\s+", " ", text).strip()

    def full(node_id):
        node = nodes[node_id]
        parts = [joined(node)] + [full(child) for child in node["children"]]
        return "\n".join(part for part in parts if part)

    units = []
    for node_id in order:
        node = nodes[node_id]
        unit = {"id": node_id, "kind": node["kind"], "number": node["number"], "text": full(node_id)}
        if node["kind"] == "section":
            unit["heading"] = node["heading"]
        else:
            unit["parent"] = node["parent"]
            parent = nodes[node["parent"]]
            if parent["kind"] == "subdivision":
                lead_line = joined(parent)
            else:
                body = parent["own"][1:]
                lead_line = re.sub(r"\s+", " ", " ".join(body)).strip() if body else None
            if lead_line:
                unit["lead"] = lead_line
        units.append(unit)
    expected = [f"crs-6-1-170{n}" for n in range(1, 10)]
    found = [unit["id"] for unit in units if unit["kind"] == "section"]
    if found != expected:
        raise RuntimeError(f"Colorado sections parsed as {found}, expected {expected}")
    return units


def import_colorado(repo, cache, retrieved):
    raw = read_cached(cache, "co_sb26_189_enrolled.pdf")
    enrolled = pdf_text(os.path.join(cache, "co_sb26_189_enrolled.pdf"), layout=True)
    signed = pdf_text(os.path.join(cache, "co_sb26_189.pdf"), layout=True)
    confirm_signed_scan(enrolled, signed)
    if "repeal and reenact" not in enrolled.lower() or "JANUARY 1, 2027" not in enrolled:
        raise RuntimeError("Enrolled SB 26-189 text does not contain the repeal clause or the 1 January 2027 date.")
    units = colorado_units(enrolled)
    meta = {
        "title": "Colorado Senate Bill 26-189, Automated decision-making technology in consequential decisions (C.R.S. §§ 6-1-1701 to 6-1-1709)",
        "edition": ("Senate Bill 26-189, enrolled act, signed 14 May 2026. Takes effect 1 January 2027, except "
                    "C.R.S. §§ 6-1-1704(4), 6-1-1705(3) and 6-1-1706(6), the insurance-rule amendment, the appropriation, "
                    "the effective-date section and the safety clause, which take effect on passage. Applies to consequential "
                    "decisions made on or after 1 January 2027. New law is stored in the capitals the act prints."),
        "official_url": "https://leg.colorado.gov/bills/sb26-189",
        "download_url": "https://leg.colorado.gov/bills/sb26-189",
        "licence": "us-government-edict",
        "attribution": ("Colorado General Assembly, Senate Bill 26-189 (leg.colorado.gov/bills/sb26-189). The stored text is the "
                        "enrolled act. Government edicts are not subject to copyright. The official compilation is the Colorado "
                        "Revised Statutes. The signed scan was used only to confirm it is the same act."),
    }
    write_source(repo, "co-aia", meta, units, raw, retrieved)
    print(f"co-aia: {len(units)} units")


def rcny_units(text):
    """6 RCNY §§ 5-300 to 5-304 from the DCWP notice of adoption."""
    start = text.index("§ 5-300")
    lines = []
    for raw in text[start:].splitlines():
        line = raw.replace("\f", " ").strip()
        if not line or re.fullmatch(r"\d{1,2}", line):
            continue
        line = re.sub(r"\s{2,}", " ", line).strip()
        if line:
            lines.append(line)

    nodes, order, section, stack = {}, [], None, []

    def add(uid, kind, number, parent, own, level=None):
        if uid in nodes:
            raise RuntimeError(f"Duplicate RCNY unit id {uid}")
        node = {"id": uid, "kind": kind, "number": number, "own": [own], "children": []}
        if parent is not None:
            node["parent"] = parent["id"]
            parent["children"].append(uid)
        nodes[uid] = node
        order.append(uid)
        return node

    for index, line in enumerate(lines):
        section_match = re.match(r"§\s*5-30(\d)\.?\s+(.*)$", line)
        if section_match:
            number = section_match.group(1)
            sid = f"rcny-5-30{number}"
            heading = section_match.group(2).strip(" .")
            section = add(sid, "section", f"§ 5-30{number}", None, f"§ 5-30{number} {heading}.", 0)
            section["heading"] = heading
            stack = [(0, section)]
            continue
        if section is None:
            continue
        roman = RCNY_ROMAN.match(line)
        letter = re.match(r"^\(([a-z])\)\s*(.*)$", line)
        digit = re.match(r"^\((\d+)\)\s*(.*)$", line)
        definition = None
        if section["id"] == "rcny-5-300" and not roman and not letter and not digit:
            definition = re.match(r"^([A-Z][^.]{2,180})\.\s+(.*)$", line)
            if definition:
                window = line + " " + (lines[index + 1] if index + 1 < len(lines) else "")
                if not re.search(r"\bmeans\b", window):
                    definition = None
        if roman or letter or digit or definition:
            if roman:
                token, rest, level = roman.group(1), roman.group(2), 3
                own = f"{token}. {rest}".strip()
            elif letter:
                token, rest, level = letter.group(1), letter.group(2), 1
                own = f"({token}) {rest}".strip()
            elif digit:
                token, rest, level = digit.group(1), digit.group(2), 2
                own = f"({token}) {rest}".strip()
            else:
                token, rest, level = re.sub(r"[^a-z0-9]+", "-", definition.group(1).lower()).strip("-"), definition.group(2), 1
                own = line
            while stack and stack[-1][0] >= level:
                stack.pop()
            parent = stack[-1][1] if stack else section
            kind = "definition" if definition else "subdivision"
            node = add(f"{parent['id']}-{token}", kind, token if definition else token, parent, own)
            if definition:
                node["heading"] = definition.group(1)
            stack.append((level, node))
            continue
        stack[-1][1]["own"].append(line)

    def joined(node):
        text = ""
        for part in node["own"]:
            # A hyphen at the end of a PDF line is part of the word ("computer-" / "based").
            if text.endswith("-") and part[:1].islower():
                text += part
            else:
                text = (text + " " + part).strip()
        return re.sub(r"\s+", " ", text).strip()

    def full(node_id):
        node = nodes[node_id]
        parts = [joined(node)] + [full(child) for child in node["children"]]
        return "\n".join(part for part in parts if part)

    units = []
    for node_id in order:
        node = nodes[node_id]
        unit = {"id": node_id, "kind": node["kind"], "number": node["number"], "text": full(node_id)}
        if node.get("heading"):
            unit["heading"] = node["heading"]
        if node.get("parent"):
            unit["parent"] = node["parent"]
            lead_line = joined(nodes[node["parent"]])
            if lead_line:
                unit["lead"] = lead_line
        units.append(unit)
    found = [unit["id"] for unit in units if unit["kind"] == "section"]
    expected = [f"rcny-5-30{n}" for n in range(0, 5)]
    if found != expected:
        raise RuntimeError(f"RCNY sections parsed as {found}, expected {expected}")
    return units


# ---------------------------------------------------------------- io

def fetch(url, accept, cache, name):
    os.makedirs(cache, exist_ok=True)
    path = os.path.join(cache, name)
    if os.path.exists(path) and os.path.getsize(path) > 0:
        with open(path, "rb") as fh:
            return fh.read()
    request = urllib.request.Request(url, headers={"Accept": accept, "Accept-Language": "eng", "User-Agent": "peritum-policy-importer"})
    with urllib.request.urlopen(request, timeout=120) as response:
        data = response.read()
    if not data:
        raise RuntimeError(f"Empty response from {url}")
    with open(path, "wb") as fh:
        fh.write(data)
    return data


def yaml_scalar(value):
    return json.dumps(value, ensure_ascii=False)


def write_source(repo, fw, meta, units, raw, retrieved):
    folder = os.path.join(repo, "content", "sources", fw)
    os.makedirs(folder, exist_ok=True)
    lines = [
        "# Imported by tools/import_sources.py. Do not edit by hand: re-run the importer.",
        f"id: {fw}",
        f"title: {yaml_scalar(meta['title'])}",
        f"edition: {yaml_scalar(meta['edition'])}",
        f"official_url: {yaml_scalar(meta['official_url'])}",
        f"download_url: {yaml_scalar(meta['download_url'])}",
        f"retrieved: {retrieved}",
        f"sha256: {hashlib.sha256(raw).hexdigest()}",
        f"licence: {yaml_scalar(meta['licence'])}",
        f"attribution: {yaml_scalar(meta['attribution'])}",
        f"units: {len(units)}",
    ]
    with open(os.path.join(folder, "source.yaml"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(lines) + "\n")
    with open(os.path.join(folder, "units.json"), "w", encoding="utf-8", newline="\n") as fh:
        json.dump(units, fh, ensure_ascii=False, indent=1)
        fh.write("\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("only", nargs="*")
    parser.add_argument("--cache", default=os.path.join(tempfile.gettempdir(), "peritum-sources"))
    parser.add_argument("--retrieved", default=datetime.date.today().isoformat())
    args = parser.parse_args()
    repo = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

    for fw, spec in SOURCES.items():
        if args.only and fw not in args.only:
            continue
        url = EU_ENDPOINT.format(celex=spec["celex"])
        raw = fetch(url, "application/xhtml+xml", args.cache, f"{spec['celex']}.xhtml")
        units = eu_units(raw.decode("utf-8"))
        attribution = EU_ATTRIBUTION + (" " + EU_CONSOLIDATED_NOTE if spec["consolidated"] else "")
        meta = dict(spec, download_url=url, licence="eu-reuse-2011-833", attribution=attribution)
        write_source(repo, fw, meta, units, raw, args.retrieved)
        kinds = {}
        for unit in units:
            kinds[unit["kind"]] = kinds.get(unit["kind"], 0) + 1
        print(f"{fw}: {len(units)} units {kinds}")

    for fw, spec in NIST_SOURCES.items():
        if args.only and fw not in args.only:
            continue
        import_nist(repo, fw, spec, args.cache, args.retrieved)

    if not args.only or "ccpa" in args.only:
        import_ccpa(repo, args.cache, args.retrieved)

    if not args.only or "co-aia" in args.only:
        import_colorado(repo, args.cache, args.retrieved)

    if not args.only or "nyc-ll144" in args.only:
        import_nyc(repo, args.cache, args.retrieved)


if __name__ == "__main__":
    sys.exit(main())
