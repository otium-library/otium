"""What you searched for lately, and what you opened from there: data/recent.json. It stays on this PC and is never sent anywhere, not even by online sync."""
from __future__ import annotations

import re
import threading

import me
from core import DATA, load_json, norm_title, now_iso, save_json

FILE = DATA / "recent.json"
LOCK = threading.Lock()
WORDS, OPENED = 10, 20
PRIVATE = lambda q: re.search(r"/u/[\w-]+", q)        # the link to a profile has a secret in it


def load():
    d = load_json(FILE, {}) or {}
    return {k: d[k] if isinstance(d.get(k), list) else [] for k in ("words", "opened")}


def words():
    return [w["q"] for w in load()["words"] if isinstance(w, dict) and w.get("q")]


def _same(a, b):
    """The same search, however it was written."""
    a, b = norm_title(a) or a.lower(), norm_title(b) or b.lower()
    return a == b


def _one(a, b):
    """The same title: one number in common, or the same name and year. A remake has another year, so it stays apart."""
    if a["medium"] == b["medium"]:
        ids = a.get("ids") or {}
        if any(str(ids.get(k)) == str(v) for k, v in (b.get("ids") or {}).items() if v):
            return True
        if a["medium"] in ("music", "book") and norm_title(a.get("creator") or "") != norm_title(b.get("creator") or ""):
            return False
    elif "anime" not in (a["medium"], b["medium"]) or not {a["medium"], b["medium"]} <= {"movie", "tv", "anime"}:
        return False
    name = norm_title(a["title"])
    return bool(name) and name == norm_title(b["title"]) and a.get("year") == b.get("year")


def titles(opened, by_id, find):
    """What was opened, each title once, the latest first: {it: yours, or None, card, of: the entries that mean it}. A film may have been
    opened before it was in the library and again since, or from two catalogues."""
    out = []
    for o in opened:
        c = o.get("card") if isinstance(o, dict) else None
        it = by_id.get(o.get("id") or (find(c) if c else None)) if isinstance(o, dict) else None
        if not (it or c):
            continue
        had = next((g for g in out if (g["it"]["id"] == it["id"] if it and g["it"] else _one(g["it"] or g["card"], it or c))), None)
        if had:
            had["of"].append(o)
            had["it"] = had["it"] or it
        else:
            out.append({"it": it, "card": c, "of": [o]})
    return out


def act(b, card=lambda key: None, sort=lambda opened: []):
    """keep, drop (a search by its words, a title by its id or key) and clear (the words, the titles, or both). `sort` is `titles` for this library."""
    op, q = b.get("op"), " ".join(str(b.get("value") or "").split())[:80]
    with LOCK:
        d = load()
        if op == "keep":                            # a search that led somewhere: something was opened, or Enter was pressed
            if len(q) >= 2 and not PRIVATE(q):
                d["words"] = [{"q": q, "at": now_iso()}, *(w for w in d["words"] if not _same(w["q"], q))][:WORDS]
            ref, key = b.get("id"), b.get("key")
            if (ref or key) and b.get("kind") not in ("person", "album", "profile"):
                one = {k: v for k, v in {"id": ref, "key": key, "card": me.slim(card(key) or {}) if key and not ref else None}.items() if v}
                if ref or one.get("card"):
                    d["opened"] = [one, *(o for o in d["opened"] if not (ref and o.get("id") == ref or key and o.get("key") == key))][:OPENED]
        elif op == "drop" and (b.get("id") or b.get("key")):
            hit = lambda o: b.get("id") and o.get("id") == b["id"] or b.get("key") and o.get("key") == b["key"]
            gone = [o for g in sort(d["opened"]) if b.get("id") and g["it"] and g["it"]["id"] == b["id"] or any(map(hit, g["of"])) for o in g["of"]]
            d["opened"] = [o for o in d["opened"] if o not in gone and not hit(o)]
        elif op == "drop":
            d["words"] = [w for w in d["words"] if w["q"] != q]
        elif op == "clear":
            what, kind = b.get("value"), b.get("kind")
            if what != "opened":
                d["words"] = []
            if what != "words":                     # only the kind that is on the screen, when one was chosen
                gone = [o for g in sort(d["opened"]) if (g["it"] or g["card"])["medium"] == kind for o in g["of"]] if kind else d["opened"]
                d["opened"] = [o for o in d["opened"] if o not in gone]
        else:
            return {"error": "that is not something this can do"}
        save_json(FILE, d)
    return {"ok": True}
