"""Replace requirement quotes with the official text from content/sources/ (backlog B2).

For every framework that has an imported source, each requirement's `text` becomes the official wording of the unit
its id names (euaia:art-26-1 -> unit art-26-1):
  - a point gets its paragraph's opening words first ("1. Personal data shall be:" + "(a) processed lawfully, ...");
  - an article-level requirement gets the article's first paragraph (the full article is in the reader);
  - an annex gets its first lines.
Only the `text` block of each entry is rewritten; every other line stays as it is. Re-run after re-importing sources.
Usage: python tools/sync_quotes.py [framework ...]
"""
import io
import json
import os
import re
import sys

# Requirements whose id does not name a single unit: the units that make up the quote.
COMPOSITE = {
    "euaia:art-5-omnibus": ["art-5-1-ba", "art-5-1-bb"],
    # The published-results and notice duties are several subdivisions of one rule.
    "nyc-ll144:rcny-published-results": ["rcny-5-303-a", "rcny-5-303-b", "rcny-5-303-c"],
    "nyc-ll144:rcny-5-304": ["rcny-5-304-a", "rcny-5-304-b", "rcny-5-304-c"],
}
REF_UPDATES = {
    "euaia:art-5-omnibus": "Art. 5(1)(ba) and (bb)",
}
# Requirements whose id is a name, not a unit id: the unit that holds their official wording.
UNIT_MAP = {
    "nyc-ll144:bias-audit-definition": "adm-20-870-bias-audit",
    "nyc-ll144:aedt-definition": "adm-20-870-automated-employment-decision-tool",
    "nyc-ll144:bias-audit": "adm-20-871-a-1",
    "nyc-ll144:publication": "adm-20-871-a-2",
    "nyc-ll144:notice-use": "adm-20-871-b-1",
    "nyc-ll144:notice-qualifications": "adm-20-871-b-2",
    "nyc-ll144:notice-data": "adm-20-871-b-3",
    "nyc-ll144:rcny-5-301": "rcny-5-301-a",
}
# Requirements whose official text is not imported. Their AI-drafted quote is removed: a wrong quote is worse than none.
UNVERIFIED = {
}
UNVERIFIED_NOTE = ("Quote removed {date}: {what} could not be imported (the site blocks automated downloads), so the AI-drafted "
                   "wording could not be checked. Save the official text into the importer cache and re-run tools/import_sources.py, "
                   "or paste the official wording here and run validate.")


TODAY = __import__("datetime").date.today().isoformat()


def yaml_value(line):
    """The value of a one-line `key: value` YAML entry, unquoted."""
    import yaml
    return str(yaml.safe_load(line.strip()).popitem()[1])


def quote_for(rid, units, order):
    uid = rid.split(":", 1)[1]
    if rid in COMPOSITE:
        parts = [units[u] for u in COMPOSITE[rid] if u in units]
        if not parts:
            return None
        lead = parts[0].get("lead")
        return "\n".join(([lead] if lead else []) + [p["text"] for p in parts])
    unit = units.get(UNIT_MAP.get(rid, uid))
    if unit is None:
        return None
    if unit["kind"] in ("point", "subdivision"):
        return (unit["lead"] + "\n" if unit.get("lead") else "") + unit["text"]
    if unit["kind"] in ("article", "section"):
        # The first paragraph or subdivision; the whole article or section is in the reader.
        first = next((units[u] for u in order if units[u].get("parent") == uid and units[u]["kind"] in ("paragraph", "subdivision")), None)
        if first is None:
            return unit["text"]
        if unit["kind"] == "section" and first.get("lead"):
            return first["lead"] + "\n" + first["text"]
        return first["text"]
    if unit["kind"] == "annex":
        return "\n".join(unit["text"].split("\n")[:4])
    return unit["text"]


def block(text):
    lines = ["  text: |-"]
    for line in text.split("\n"):
        lines.append("    " + line if line else "")
    return lines


def sync(fw):
    units_list = json.load(open(f"content/sources/{fw}/units.json", encoding="utf-8"))
    units = {u["id"]: u for u in units_list}
    order = [u["id"] for u in units_list]
    path = f"content/frameworks/{fw}/requirements.yaml"
    raw = io.open(path, encoding="utf-8").read()
    newline = "\r\n" if "\r\n" in raw else "\n"
    lines = raw.replace("\r\n", "\n").split("\n")

    out, i, changed, missing = [], 0, 0, []
    while i < len(lines):
        line = lines[i]
        m = re.match(r"^- id: (\S+)\s*$", line)
        if not m:
            out.append(line)
            i += 1
            continue
        rid = m.group(1)
        j = i + 1
        while j < len(lines) and not lines[j].startswith("- id:"):
            j += 1
        item = lines[i:j]
        quote = quote_for(rid, units, order)
        if quote is None and rid not in UNVERIFIED:
            missing.append(rid)
            out.extend(item)
            i = j
            continue
        # drop the old text block ("  text:" plus its indented continuation lines) and any earlier marker comment
        kept, k = [], 0
        while k < len(item):
            if item[k].startswith("  # text:"):
                k += 1
                continue
            if rid in UNVERIFIED and item[k].startswith("  verify_note:"):
                old = item[k]
                if "Quote removed" not in old:
                    kept.append("  verify: true" if not any(l.startswith("  verify:") for l in item) else None)
                    kept.append("  verify_note: " + json.dumps(UNVERIFIED_NOTE.format(date=TODAY, what=UNVERIFIED[rid]) + " Earlier note: " + yaml_value(old), ensure_ascii=False))
                else:
                    kept.append(old)
                k += 1
                continue
            if item[k].startswith("  text:"):
                k += 1
                while k < len(item) and (item[k].startswith("    ") or item[k].strip() == "" and k + 1 < len(item) and item[k + 1].startswith("    ")):
                    k += 1
                continue
            if rid in REF_UPDATES and item[k].startswith("  ref:"):
                kept.append(f'  ref: "{REF_UPDATES[rid]}"')
                k += 1
                continue
            kept.append(item[k])
            k += 1
        kept = [line for line in kept if line is not None]
        if rid in UNVERIFIED:
            out.extend(kept)
            changed += 1
            i = j
            continue
        # insert the official text after the title line (or after ref when there is no title)
        anchor = next((n for n, l in enumerate(kept) if l.startswith("  title:")), None)
        if anchor is None:
            anchor = next((n for n, l in enumerate(kept) if l.startswith("  ref:")), 0)
        kept[anchor + 1:anchor + 1] = [f"  # text: official wording from content/sources/{fw} (tools/sync_quotes.py)"] + block(quote)
        out.extend(kept)
        changed += 1
        i = j

    io.open(path, "w", encoding="utf-8", newline="").write(newline.join(out))
    print(f"{fw}: {changed} quotes set from the official text; no unit for {missing}")


def main():
    only = sys.argv[1:]
    for fw in sorted(os.listdir("content/sources")):
        if not only or fw in only:
            sync(fw)


if __name__ == "__main__":
    main()
