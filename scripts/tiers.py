"""Your tier lists: as many as you like, each with a name of your own and rows from S to F. One file, data/tiers.json.

Below F stands "Unranked" (`U`): what is in the list and has no tier yet. It is collected there first and sorted afterwards.

A list keeps a small card of every title in it, so a title does not have to be in your library to stand there, and placing it changes neither
the library nor a rating. Nothing here is sent to a site. `add_page` is the search that fills a list.
"""
from __future__ import annotations

import re
import threading
import uuid

import catalog
import images
import lookup
import me
import people
import shelves as S
import sift
import tunes
import world as W
from core import DATA, load_json, norm_title, now_iso, save_json, stable_id

FILE = DATA / "tiers.json"
LOCK = threading.RLock()
RANKS = ("S", "A", "B", "C", "D", "F")
ROWS = (*RANKS, "U")                    # U: unranked
LONG = 80                               # the longest name of a list
MOST = 5000                             # so many titles go into a list with one press
SEEN: dict = {}                         # the cards that were on the screen lately, so that placing one asks nobody again
GONE: dict = {}                         # what was deleted since the start, for "Undo"
MADE: dict = {}                         # who was asked for lately -> what is theirs


def load():
    """Only what has the right shape: list id -> {name, at, in: {ref: {row, pos, at, card}}}."""
    out = {}
    for lid, one in ((load_json(FILE, {}) or {}).get("lists") or {}).items():
        if isinstance(one, dict) and isinstance(one.get("name"), str):
            out[lid] = {**one, "in": {r: e for r, e in (one.get("in") or {}).items() if whole(e)}}
    return out


def whole(e):
    return isinstance(e, dict) and e.get("row") in ROWS and isinstance(e.get("pos"), (int, float)) and isinstance(e.get("card"), dict) and bool(e["card"].get("title")) and e["card"].get("medium") in W.KINDS


def save(lists):
    save_json(FILE, {"lists": lists})


class _where:
    """Says where a card stands in this list: its ref, or None. Asked the way the library is asked: the same film from two catalogues is one film."""

    def __init__(self, one):
        self.keys, self.have = {}, W.Have({})
        for r, e in one["in"].items():
            self.add(r, e["card"])

    def add(self, ref, c):
        if c.get("key"):
            self.keys[c["key"]] = ref
        self.have.add({"id": ref, "medium": c["medium"], "title": c["title"], "year": c.get("year"), "ids": c.get("ids") or {}, "creator": c.get("creator"), "extra": {}})

    def __call__(self, c):
        return self.keys.get(c.get("key")) or self.have.find(c)


def of_item(it):
    """The card of something in the library."""
    return me.slim({**it, "key": lookup.key_for(it), "url": None})


def _row(one, row, but=None):
    return sorted((r for r, e in one["in"].items() if e["row"] == row and r != but), key=lambda r: (one["in"][r]["pos"], r))


def _seat(one, row, ref, n=None):
    """A number between its two neighbours, so moving one title changes that title alone. That is what online sync needs."""
    line = _row(one, row, but=ref)
    n = len(line) if n is None else max(0, min(len(line), n))
    at = [one["in"][r]["pos"] for r in line]
    low, high = at[n - 1] if n else None, at[n] if n < len(at) else None
    if low is None or high is None:
        return (low if low is not None else high if high is not None else 0) + (1 if high is None else -1)
    if high - low < 1e-6:                                  # no room left between them: the row is numbered anew
        for i, r in enumerate(line):
            one["in"][r]["pos"] = float(i)
        return n - 0.5
    return (low + high) / 2


def _name(text):
    return " ".join(str(text or "").split())[:LONG]


def _add(one, c, row, pos):
    kept = me.slim(c)
    ref = stable_id({"medium": kept["medium"], "title": kept["title"], "year": kept.get("year"), "ids": kept.get("ids") or {}})
    while ref in one["in"]:                                # two songs of one name
        ref += "-2"
    one["in"][ref] = {"row": row, "pos": pos, "at": now_iso(), "card": kept}
    return ref


def act(b, lib, card):
    """new, name, drop, undrop, put, and many titles at once: collect (unranked, what is not in the list yet) and uncollect. `card` finds what stands behind a key."""
    op, lid = b.get("op"), b.get("list")
    if op == "put" and b.get("tier") not in (*ROWS, "", None):
        return {"error": "there is no such tier"}
    it = c = None
    if op == "put" and not b.get("ref"):                    # before the lock: a catalogue may take its time
        it = next((i for i in lib["items"] if i["id"] == b["id"]), None) if b.get("id") else None
        c = of_item(it) if it else SEEN.get(b.get("key")) or card(b.get("key"))
        if not c or c.get("medium") not in W.KINDS:
            return {"error": "this title could not be found"}
    if op in ("collect", "uncollect"):
        own = {i["id"]: i for i in lib["items"]}
        c = [x for k in (b.get("keys") or [])[:MOST] for x in [of_item(own[k]) if k in own else SEEN.get(k)] if x and x.get("medium") in W.KINDS]
    with LOCK:
        lists = load()
        if op == "new":
            name = _name(b.get("name"))
            if not name:
                return {"error": "a tier list needs a name"}
            lid = uuid.uuid4().hex[:10]
            lists[lid] = {"name": name, "at": now_iso(), "in": {}}
        elif op == "undrop" and lid in GONE:
            lists[lid] = GONE.pop(lid)
        elif lid not in lists:
            return {"error": "this tier list is not there any more"}
        elif op == "name":
            name = _name(b.get("name"))
            if not name:
                return {"error": "a tier list needs a name"}
            lists[lid]["name"] = name
        elif op == "drop":
            GONE[lid] = lists.pop(lid)
        elif op == "put":
            one = lists[lid]
            ref = b.get("ref") or _where(one)(c)
            if b.get("tier"):
                old = one["in"].get(ref) or GONE.get((lid, ref))
                if not old and not c:
                    return {"error": "this title could not be found"}
                if old:
                    one["in"][ref] = {"row": b["tier"], "pos": _seat(one, b["tier"], ref, b.get("n")), "at": now_iso(), "card": old["card"]}
                else:
                    _add(one, c, b["tier"], _seat(one, b["tier"], None, b.get("n")))
            elif ref:
                if ref in one["in"]:
                    GONE[lid, ref] = one["in"].pop(ref)
        elif op == "collect":
            one = lists[lid]
            at, pos = _where(one), _seat(one, "U", None)
            for x in c:
                if not at(x):
                    at.add(_add(one, x, "U", pos), x)
                    pos += 1
        elif op == "uncollect":                            # "Undo": what has been given a tier since then stays
            one = lists[lid]
            at = _where(one)
            for x in c:
                ref = at(x)
                if ref in one["in"] and one["in"][ref]["row"] == "U":
                    GONE[lid, ref] = one["in"].pop(ref)
        else:
            return {"error": "that is not something this can do"}
        save(lists)
    return {"ok": True, "id": lid}


# ------------------------------------------------------------------ what the window shows

def _tile(c, by_id, have):
    """As it is now: with your own cover once it is yours."""
    it = by_id.get(have.find(c))
    t = S.slim(S.from_item(it)) if it else S.slim(S.from_card({**c, "key": c.get("key") or ""}))
    return {k: v for k, v in {**t, "mine": bool(it), "progress": None}.items() if v}


def _count(one):
    return len(one["in"])


def _left(one):
    """How many have no tier yet."""
    return sum(1 for e in one["in"].values() if e["row"] == "U")


def overview(q, lib):
    """Every list, the newest first. With `id` or `key` also the row that title has in each."""
    lists, by_id, have = load(), {i["id"]: i for i in lib["items"]}, W.Have(lib)
    it, c = by_id.get(q.get("id")), None
    if q.get("id") or q.get("key"):
        c = of_item(it) if it else SEEN.get(q.get("key")) or {"key": q.get("key"), "medium": q.get("kind") or "movie", "title": q.get("title") or "", "year": int(q["year"]) if (q.get("year") or "").isdigit() else None}
    out = []
    for lid, one in sorted(reversed(lists.items()), key=lambda x: x[1].get("at") or "", reverse=True):
        ref = _where(one)(c) if c else None
        best = [r for row in ROWS for r in _row(one, row)]
        out.append({"id": lid, "name": one["name"], "count": _count(one), "left": _left(one), "row": one["in"][ref]["row"] if ref else "",
                    "tiles": [] if c else [_tile(one["in"][r]["card"], by_id, have) for r in best[:5]]})
    return {"lists": out}


def page(q, lib):
    """One list, row by row."""
    one = load().get(q.get("list"))
    if not one:
        return {"error": "this tier list is not there any more"}
    by_id, have = {i["id"]: i for i in lib["items"]}, W.Have(lib)
    return {"id": q["list"], "name": one["name"], "count": _count(one), "left": _left(one),
            "rows": [{"title": row, "shape": "tier", "tiles": [{**_tile(one["in"][r]["card"], by_id, have), "ref": r, "tier": row} for r in _row(one, row)]} for row in ROWS]}


# ------------------------------------------------------------------ filling a list

PLAIN = {"my", "the", "of", "all", "time", "best", "top", "worst", "ranked", "ranking", "rank", "tier", "list", "tierlist", "favourite", "favorite", "favourites", "favorites", "by", "every", "from", "and", "a", "in", "to"}
WORDS = {"movie": {"movie", "movies", "film", "films"}, "tv": {"tv", "series", "show", "shows"}, "anime": {"anime"}, "game": {"game", "games"}, "manga": {"manga"}, "book": {"book", "books", "novels"}, "music": {"music", "song", "songs"}}


def hint(name):
    """What a list with this name is likely filled with: "Christopher Nolan Movies" is a search for a name, among films."""
    parts = re.findall(r"[^\s,:()]+", name)
    kind = next((k for k, w in WORDS.items() if any(p.lower() in w for p in parts)), "")
    left = [p for p in parts if p.lower() not in PLAIN | set().union(*WORDS.values()) and not re.fullmatch(r"\d+|\d+'?s", p.lower())]
    return {"q": " ".join(left), "kind": kind}


def _card(c, it, at, one):
    """A card of the search: the picture, the name, the line under it, and the row it has in this list."""
    if c.get("key"):
        if len(SEEN) > MOST:                               # the oldest go: what is on the screen can still be placed
            for k in list(SEEN)[:500]:
                SEEN.pop(k, None)
        SEEN[c["key"]] = me.slim(c)
    t = S.from_item(it) if it else S.from_card(c)
    src = it or c
    ref = at(of_item(it) if it else c)
    by = src.get("creator") if src["medium"] in ("music", "book", "manga") else None
    note = f"You gave it {it['rating']:g}" if it and it.get("rating") else "In your library" if it else None
    return S._clean({"id": it["id"] if it else None, "key": t.get("key") or c.get("key"), "kind": src["medium"], "title": t["title"], "poster": images.small(t.get("poster")), "wide": images.small(t.get("wide"), wide=True), "mine": bool(it),
                     "sub": S._line(S.ONE.get(src["medium"]), src.get("year")), "meta": by or ", ".join(sift.genres_of(src)[:2]) or None, "why": note, "tier": one["in"][ref]["row"] if ref else None})


def _human(name, kinds):
    """Without a TMDB key: who has this name, and what they directed or played in. Wikidata knows that, Wikipedia has the pictures."""
    who = next((p for p in sift.on_screen(name, "who", None) if norm_title(p[1]) == norm_title(name)), None)
    out = sift.on_wikidata(who[0][3:], ("P57", "P161"), kinds) if who else None
    return (who[1], out) if out else None


def made_by(text, key):
    """(name, what is theirs) for the person whose name was typed, or None."""
    near = (norm_title(text), bool(key))
    if len(near[0].split()) < 2 or near in MADE:             # one word is hardly ever a person who is meant
        return MADE.get(near)
    got = None
    if key:
        who = max((p for p in catalog.tmdb_people(W.tmdb_get("search/person", key, query=text).get("results") or []) if norm_title(p["title"]) == near[0]), key=lambda p: p.get("votes") or 0, default=None)
        if who:
            d = people.read(who["key"], key)
            cards = list({c["key"]: c for _, row in d["rows"] for c in row}.values())
            theirs = [c for c in cards if c.get("made")]     # a director's own films before the ones they are only seen in
            got = d["name"], theirs if len(theirs) >= 3 else cards
    else:
        got = _human(text, ("movie", "tv", "anime"))
    MADE[near] = got
    return got


def add_page(q, lib, tmdb, on):
    """What can be placed, by a text, by filters, or both. Nothing asked: your own titles. `by=1` asks for the person whose name was typed."""
    one = load().get(q.get("list"))
    if not one:
        return {"error": "this tier list is not there any more"}
    text, kind, mine = (q.get("q") or "").strip()[:80], q.get("kind") if q.get("kind") in W.KINDS else "", q.get("src") != "all"
    typed, page = len(text) >= 2, max(1, int(q.get("page") or 1))
    f = sift.read(q, kind, mine, typed, tmdb)
    by_id, have, at = {i["id"]: i for i in lib["items"]}, W.Have(lib), _where(one)
    own = [i for i in lib["items"] if not i.get("hidden") and (i["medium"] == kind if kind else i["medium"] in on)]
    base = {"name": one["name"], "count": _count(one), "left": _left(one), "hint": hint(one["name"]), "kinds": [{"value": k, "label": S.NAMES[k]} for k in on], "rows": [], "more": False, "page": page,
            "groups": sift.groups(kind, mine, typed, q, f, tmdb, own), "narrow": sift.active(f)}
    words, near = norm_title(text).split(), norm_title(text)

    def cards(found):
        return [_card(c, by_id.get(have.find(c)), at, one) for c in found]

    def yours(items):
        return [_card(of_item(i), i, at, one) for i in items]

    def row(title, tiles):
        return [{"title": title, "shape": "card", "tiles": tiles}] if tiles else []

    def says(c):
        t = norm_title(c["title"])
        return all(w in t + " " + norm_title(c.get("creator") or "") for w in words)
    if q.get("by"):                                          # a name that was typed, not picked
        try:
            got = made_by(text, tmdb) if not (f.get("who") or f.get("cast")) else None
        except (RuntimeError, ValueError, KeyError, TypeError):
            got = None
        found = [c for c in got[1] if kind in ("", c["medium"]) and (not mine or have.find(c)) and sift.fits(c, f)] if got else []
        return {**base, "rows": row(f"By {got[0]}", cards(sorted(found, key=lambda c: -(c.get("year") or 0)))) if found else []}
    if f.get("who") or f.get("cast"):                        # one person: all of their titles are here at once
        try:
            found = sift.theirs(f, tmdb)
        except (RuntimeError, ValueError, KeyError, TypeError):
            return {**base, "error": "their titles could not be read just now"}
        found = [c for c in found if kind in ("", c["medium"]) and c["medium"] in W.KINDS and (not words or says(c))]
        name = " with ".join(x for x in (f["who_name"], f["cast_name"]) if x) or "Their titles"
        if mine:
            refs = dict.fromkeys(filter(None, map(have.find, found)))
            found = sift.in_order([by_id[r] for r in refs if sift.mine_fits(by_id[r], f, {})], True, f)
            return {**base, "rows": row(f"{name}, in your library", yours(found))}
        return {**base, "rows": row(name, cards(sift.in_order([c for c in found if sift.fits(c, f)], False, f)))}
    songs = tunes.shelves() if kind == "music" and f["genre"] else {}
    if typed:
        near_ones = [i for i in own if words and says(i) and (sift.mine_fits(i, f, songs) if mine else sift.fits(i, {**f, "score": 0}, ("lang",)))]
        near_ones.sort(key=lambda i: (not norm_title(i["title"]).startswith(near), i["medium"] == "music", i["title"]))
        rows = row("In your library", yours(near_ones[:60]))
        if mine:
            return {**base, "rows": rows}
        got = catalog.search(text, tmdb, have, kind or None, patience=float(q.get("wait") or 2.5))
        shown, by_kind = {i["id"] for i in near_ones[:60]}, {}
        for c in got["items"]:
            if c.get("in") not in shown and sift.fits(c, f):
                by_kind.setdefault(c["medium"], []).append(c)

        def rank(c):
            t = norm_title(c["title"])
            return (0 if t == near else 1 if t.startswith(near) else 2 if all(w in t for w in words) else 3, c["medium"] == "music")
        for k, found in sorted(by_kind.items(), key=lambda x: min(map(rank, x[1]))):
            rows += row(S.NAMES[k], cards(sorted(found, key=rank)[:40]))
        return {**base, "rows": rows, "more": got["more"]}
    if mine or not kind and not sift.active(f):              # yours, all of it or what the filters leave of it
        items = sift.in_order([i for i in own if (kind or i["medium"] != "music") and sift.mine_fits(i, f, songs)], True, f) if mine else sorted((i for i in own if i["medium"] != "music"), key=S.last, reverse=True)
        cut, title = items[(page - 1) * sift.SIZE:page * sift.SIZE], f"Your {S.MANY[kind]}" if kind else "In your library" if mine else "Lately yours"
        return {**base, "rows": row(title, yours(cut)), "next": len(items) > page * sift.SIZE}
    if not kind:                                             # filters without a kind: a few of each
        return {**base, "rows": [r for k, found in sift.across(on, f, tmdb) for r in row(S.NAMES[k], cards(found))]}
    found, last, more = sift.browse(kind, f, page, tmdb)
    return {**base, "rows": row(f"{S.NAMES[kind]} that match" if sift.active(f) else f"All {S.MANY[kind]}", cards(found)), "next": more, "page": last}
