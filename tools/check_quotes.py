"""Compare stored requirement quotes with the imported official text (backlog B2).

Development aid. The binding check is the C# validator rule; this script prints a per-requirement report.
Usage: python tools/check_quotes.py [-v]
"""
import io
import json
import os
import re
import sys

import yaml


def norm(text):
    text = text.replace("’", "'").replace("‘", "'").replace("“", '"').replace("”", '"')
    text = text.replace("–", "-").replace("—", "-").replace(" ", " ")
    text = re.sub(r"\s+", " ", text).strip()
    text = re.sub(r"^(\d+\.|\([a-z0-9]+\))\s+", "", text)
    return text.rstrip(" .;:,").strip('"').strip()


def main():
    verbose = "-v" in sys.argv
    for fw in sorted(os.listdir("content/sources")):
        units = json.load(open(f"content/sources/{fw}/units.json", encoding="utf-8"))
        byid = {u["id"]: norm(u["text"]) for u in units}
        whole = " ".join(byid.values())
        reqs = yaml.safe_load(io.open(f"content/frameworks/{fw}/requirements.yaml", encoding="utf-8"))
        counts = {}
        lines = []
        for req in reqs:
            rid = req["id"]
            uid = rid.split(":", 1)[1]
            text = req.get("text")
            if not text:
                status = "no-text"
            else:
                # Every line of the quote must appear word for word in the official text (points carry their lead-in line).
                quote_lines = [norm(line) for line in text.splitlines() if line.strip()]
                missing = [line for line in quote_lines if line not in whole]
                status = "official" if not missing else "not-found"
            counts[status] = counts.get(status, 0) + 1
            lines.append(f"  {rid:24} {status:16} unit={'yes' if uid in byid else 'NO'}")
        print(f"{fw}: {counts}")
        if verbose:
            print("\n".join(line for line in lines if " official " not in line))


if __name__ == "__main__":
    main()
