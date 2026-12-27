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


def act(b, card=lambda key: None):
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
        elif op == "drop":
            d["words"] = [w for w in d["words"] if w["q"] != q]
        elif op == "clear":
            d = {"words": [], "opened": []}
        else:
            return {"error": "that is not something this can do"}
        save_json(FILE, d)
    return {"ok": True}
