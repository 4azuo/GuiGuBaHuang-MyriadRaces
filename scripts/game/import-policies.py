"""
The catalogue of the policies of the website (FPage GET /tol/v1/policies/catalogue, docs/MyriadRaces/06-Policies.md)
imported into the mod, for its offline mode and its Policies window:

- ModConf/policies_configs.json: the policies, their default and options, the effects of each option (its "Council"
  section, the numbers of the offline vote, is kept);
- ModConf/policies_localText.json: the names and texts (keys mr_polc_*, ids from -1300008100 down): en, ch (the zh of the
  website); tc and kr kept when the English text did not change (else left to the Translate tool); the other entries of
  the file (mr_pol_*: the window) are kept as they are;
- ModConf/vi/policies_localText.json: the vi of the website for the same keys (the other entries kept).

The other languages: GuiGuBaHuang-ModLib/Translate (run.py --path policies_localText.json --preserve-translations).

Usage: python scripts/game/import-policies.py [--url URL | --file catalogue.json]
"""
import argparse
import json
import os
import sys
import urllib.request

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MODCONF = os.path.join(REPO, "3849553033", "ModProject", "ModConf")
URL = "https://fpage.site/api/public/tol/v1/policies/catalogue"
CONF = "policies_configs.json"
TEXT = "policies_localText.json"
PREFIX = "mr_polc_"
FIRST_ID = -1300008100
LAST_ID = -1300008999


def key_of(*parts):
    """mr_polc_<policy>[__<option>] (the ids of the website: '-' becomes '_')."""
    return PREFIX + "__".join(p.replace("-", "_") for p in parts)


def read_json(path, default):
    if not os.path.exists(path):
        return default
    with open(path, encoding="utf-8-sig", newline="") as f:
        return json.load(f)


def write_json(path, data, entries=False):
    # the localText files: one entry a line (as the other files of the mod); LF
    if entries:
        text = "[\n" + ",\n".join("  " + json.dumps(e, ensure_ascii=False, separators=(",", ":")) for e in data) + "\n]\n"
    else:
        text = json.dumps(data, ensure_ascii=False, indent=2) + "\n"
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--url", default=URL)
    ap.add_argument("--file", help="a catalogue saved before (instead of the website)")
    a = ap.parse_args()
    if a.file:
        with open(a.file, encoding="utf-8-sig") as f:
            cat = json.load(f)
    else:
        req = urllib.request.Request(a.url, headers={"X-Fouru-Client": "tol/myriad-races-import"})
        with urllib.request.urlopen(req, timeout=30) as r:
            cat = json.loads(r.read().decode("utf-8"))
    policies = cat.get("policies") or []
    if not policies:
        sys.exit("no policies in the catalogue")

    # ---- the configs (the Council section kept)
    conf_path = os.path.join(MODCONF, CONF)
    old = read_json(conf_path, {})
    conf = {
        "Version": cat.get("version", ""),
        "Council": old.get("Council", {}),
        "Policies": [
            {
                "Id": p["id"],
                "Default": p.get("default", "normal"),
                "Options": [{"Id": o["id"], "Effects": [{"Key": e["key"], "Op": e["op"], "Value": e["value"]} for e in o.get("effects", [])]} for o in p["options"]],
            }
            for p in policies
        ],
    }
    write_json(conf_path, conf)

    # ---- the texts: (key, en, zh, vi)
    texts = []
    for p in policies:
        texts.append((key_of(p["id"]), p["name"], ))
        texts.append((key_of(p["id"]) + "_desc", p["desc"]))
        for o in p["options"]:
            texts.append((key_of(p["id"], o["id"]), o["name"]))
            texts.append((key_of(p["id"], o["id"]) + "_desc", o["desc"]))
    if FIRST_ID - len(texts) + 1 < LAST_ID:
        sys.exit(f"{len(texts)} texts: more than the ids {FIRST_ID}..{LAST_ID}")

    main_path = os.path.join(MODCONF, TEXT)
    old_main = read_json(main_path, [])
    kept = [e for e in old_main if not str(e.get("key", "")).startswith(PREFIX)]
    before = {e["key"]: e for e in old_main if str(e.get("key", "")).startswith(PREFIX)}
    out = list(kept)
    ids = {}
    for i, (k, t) in enumerate(texts):
        id_ = FIRST_ID - i
        ids[k] = id_
        e = {"id": id_, "key": k, "en": t["en"], "ch": t["zh"]}
        was = before.get(k)
        if was and was.get("en") == t["en"]:
            for lang in ("tc", "kr"):
                if was.get(lang):
                    e[lang] = was[lang]
        out.append(e)
    write_json(main_path, out, entries=True)

    vi_path = os.path.join(MODCONF, "vi", TEXT)
    old_vi = read_json(vi_path, [])
    out_vi = [e for e in old_vi if not str(e.get("key", "")).startswith(PREFIX)]
    for k, t in texts:
        out_vi.append({"id": str(ids[k]), "key": k, "en|ch|tc|kr": t["vi"]})
    write_json(vi_path, out_vi, entries=True)

    # the other locale files: entries whose English changed are dropped (translated again)
    changed = {k for k, t in texts if before.get(k, {}).get("en") not in (None, t["en"])}
    gone = set(before) - set(ids)
    for d in sorted(os.listdir(MODCONF)):
        path = os.path.join(MODCONF, d, TEXT)
        if d == "vi" or not os.path.isfile(path):
            continue
        rows = read_json(path, [])
        rows2 = [r for r in rows if r.get("key") not in changed and r.get("key") not in gone]
        for r in rows2:
            if r.get("key") in ids:
                r["id"] = str(ids[r["key"]])
        if rows2 != rows:
            write_json(path, rows2, entries=True)

    print(f"catalogue {conf['Version']}: {len(policies)} policies, {sum(len(p['options']) for p in policies)} options, {len(texts)} texts"
          f" ({len(changed)} changed, {len(gone)} gone)")


if __name__ == "__main__":
    main()
