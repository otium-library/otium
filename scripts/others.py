"""Profiles of other people, inside the app: found by name, or opened with the link somebody sent you. The other side is `service/people.js`.

Only who chose "Everybody" can be found. A link that is not for everybody has a secret in it: it goes to Otium's service and to nobody else, and is not kept.
Nobody needs an account to look, and the service is not told who does.
"""
import re
import threading
import time
import urllib.parse
from concurrent.futures import ThreadPoolExecutor
from concurrent.futures import wait as wait_for

import accounts
import cloud
import images
import lookup
import online
import pages
import shelves as S
import world as W
from core import norm_title

KEY = re.compile(r"profile:([a-z0-9][a-z0-9-]{1,22}[a-z0-9])(?::([\w-]{16,64}))?")
FACES = ("/api/people/face?", "/api/people/banner?")
WAIT = 9                    # seconds. Titles from ten catalogues are there by then
SOUGHT: dict = {}           # what was asked for in the last minute
LOCK = threading.Lock()
POOL = ThreadPoolExecutor(max_workers=3)


def ours(text):
    """Whether this is an address of a profile, or on its way to being one. Then no catalogue may see it."""
    host = urllib.parse.urlsplit(accounts.DOOR).netloc
    return bool(host) and host.lower() in (text or "").lower()


def _from_link(text):
    m = re.search(r"/u/([A-Za-z0-9-]{3,24})(?:/([\w-]{16,64}))?/?(?:[?#]|$)", text)
    return f"profile:{m[1].lower()}" + (f":{m[2]}" if m[2] else "") if m else None


def _face(way):
    return accounts.DOOR + way if isinstance(way, str) and way.startswith(FACES) else ""


def _picture(url):
    """The picture of a person, from the service. Never from anywhere it sends us to."""
    with cloud.OPEN.open(images.urllib.request.Request(url, headers={"User-Agent": images.AGENT}), timeout=WAIT) as r:
        return r.read(1_400_000), r.headers.get("Content-Type", "")


images.OWN.append((lambda url: bool(accounts.DOOR) and url.startswith(tuple(accounts.DOOR + f for f in FACES)), _picture))


def _tile(p, key):
    return S._clean({"key": key, "kind": "profile", "title": p.get("name") or p["handle"], "sub": f"@{p['handle']}", "poster": _face(p.get("face"))})


def _get(key):
    m = KEY.fullmatch(key or "")
    if not m:
        raise LookupError
    return online._ask("GET", "get?" + urllib.parse.urlencode({"handle": m[1], **({"key": m[2]} if m[2] else {})}), missing=LookupError, wait=WAIT)


def _seek(text):
    if ours(text):
        key = _from_link(text)
        try:
            return [_tile(_get(key), key)] if key else []
        except LookupError:
            return []
    return [_tile(p, f"profile:{p['handle']}") for p in online._ask("GET", "find?" + urllib.parse.urlencode({"q": text}), wait=WAIT).get("people") or []]


def look(text, patience=2.5):
    """(tiles, whether they are still on their way, what went wrong)"""
    text = text.strip().removeprefix("@")
    if len(text) < 2:
        return [], False, ""
    ask, now = text if ours(text) else text.lower(), time.time()
    with LOCK:
        for k in [k for k, (at, _) in SOUGHT.items() if now - at > 60]:
            del SOUGHT[k]
        if ask not in SOUGHT:
            SOUGHT[ask] = (now, POOL.submit(_seek, ask))
        job = SOUGHT[ask][1]
    if not wait_for([job], timeout=max(0, patience)).done:
        return [], True, ""
    try:
        return job.result(), False, ""
    except (RuntimeError, OSError, ValueError, KeyError, TypeError, AttributeError) as e:
        with LOCK:
            SOUGHT.pop(ask, None)
        return [], False, str(e) if isinstance(e, RuntimeError) else "The profiles are not reachable just now."


def search(q, cards):
    """The search of the app: titles from every catalogue, and the profiles of people beside them."""
    text, kind = (q.get("q") or "").strip(), q.get("kind") or None
    if not online.offered():
        return pages.search(q, cards)
    wait, link = float(q.get("wait") or 2.5), ours(text)
    if kind == "profile" or link or (text.startswith("@") and kind is None):
        tiles, more, problem = look(text[:300], wait)
        row = S._clean({"title": "Profiles", "shape": "round", "tiles": tiles}) if tiles else None
        return {"q": text, "recent": pages.recent.words() if len(text) < 2 else [], "rows": [row] if row else [], "more": more, "missing": [], "people": True, "problem": problem}
    d = pages.search(q, cards)
    if kind is None and len(text) >= 2:
        tiles, more, _ = look(text[:80], 0 if d["more"] else wait)       # the titles are here: only now is it worth waiting for people
        d["more"] = d["more"] or more
        if tiles:
            exact = any(norm_title(text) in (norm_title(t["title"]), norm_title(t["sub"])) for t in tiles)
            d["rows"].insert(min(2, len(d["rows"])) if exact else len(d["rows"]), S._clean({"title": "Profiles", "shape": "round", "tiles": tiles}))
    return d


def _title(t, have, whose=""):
    """A title on somebody's profile. It opens as they have it (`theirs`); from there, or where the profile says no more, it has its page here if Otium knows its number, otherwise the address they gave."""
    key, kind = t.get("key") or "", t.get("kind") or ""
    out = {"kind": kind, "title": t["title"], "poster": t.get("poster"), "back": t.get("back"), "year": t.get("year")}
    if kind in W.KINDS and lookup.KEY.match(key):
        out["key"] = key
    elif t.get("url"):
        out["link"] = t["url"]
    site, _, number = key.rpartition("-")
    mine = have.find({"medium": kind, "title": t["title"], "year": t.get("year"), "ids": {site.split("-")[0]: number} if number else {}}) if kind in W.KINDS and kind != "music" else None
    if mine:
        out.pop("link", None)
        out.update(id=mine, mine=True)
    if whose and t.get("ref"):
        out["theirs"] = S.ask(key=whose, title=t["ref"])
    return out


def _day(day):
    try:
        d = time.strptime(day or "", "%Y-%m-%d")
    except ValueError:
        return ""
    return f"{d.tm_mday} {time.strftime('%B', d)}" + (f" {d.tm_year}" if d.tm_year != time.localtime().tm_year else "")


def _hours(x):
    return "" if not x else "1 hour" if x == 1 else f"{x:g} hours" if x < 10 else f"{x:,.0f} hours"


GONE = "There is no profile here any more, or its owner has not made it public. If somebody sent you a link, ask them for a new one."
ORDER = ("movie", "tv", "anime", "game", "book", "manga", "music")
PARTS = {"loved": "Loved most", "played": "Most played", "feats": "Achievements by game", "lately": "Lately", "plan": "Wants to get to"}
LONG: dict = {}             # whole lists of other people, for a few minutes: scrolling and narrowing them asks nobody
STATE = {k: {**v, "planned": "Planned"} for k, v in pages.STATUS.items()}


def _of(t):
    return {"sub": f"All {t['total']:,}" if t["done"] == t["total"] else f"{t['done']:,} of {t['total']:,}", "progress": t["done"] / t["total"]}


def _whole(key, what):
    now = time.time()
    with LOCK:
        for k in [k for k, (at, _) in LONG.items() if now - at > 300]:
            del LONG[k]
        if (key, what) in LONG:
            return LONG[key, what][1]
    m = KEY.fullmatch(key or "")
    if not m:
        raise LookupError
    got = online._ask("GET", "list?" + urllib.parse.urlencode({"handle": m[1], "of": what, **({"key": m[2]} if m[2] else {})}), missing=LookupError, wait=WAIT)
    with LOCK:
        LONG[key, what] = (now, got)
        while len(LONG) > 12:
            del LONG[next(iter(LONG))]
    return got


def listing(q, lib, limit=pages.PAGE):
    """All of one kind that somebody shows, or the whole of a long part of their profile, narrowed and sorted here."""
    key, what, kind = q.get("key"), q.get("of") or "", q.get("of") if q.get("of") in ORDER else None
    if not kind and what not in PARTS:
        raise ValueError("unknown list")
    try:
        got = _whole(key, what)
    except LookupError:
        return {"error": "This list is not on the profile any more."}
    except RuntimeError as e:
        return {"error": str(e)}
    all_, page, till = got["tiles"], max(1, int(q.get("page") or 1)), 0
    till = page - 1 + max(1, min(200, int(q.get("pages") or 1)))
    names, by = STATE.get(kind, {}) if kind else {k: S.MANY[k].capitalize() for k in ORDER}, "state" if kind else "kind"
    have = {s: n for s in names if (n := sum(1 for t in all_ if t.get(by) == s))}
    show, text, groups = q.get("status") if q.get("status") in have else "", norm_title(q.get("q") or ""), []
    if len(have) > 1:
        groups.append({"key": "status", "title": "Show", "value": show or "", "options": [{"value": "", "label": f"Everything ({len(all_)})"}] + [{"value": s, "label": f"{names[s]} ({n})"} for s, n in have.items()]})
    some = [t for t in all_ if (not show or t.get(by) == show) and (not text or text in norm_title(t["title"]) or text in norm_title(t.get("by") or ""))]
    genres: dict = {}
    for t in all_:
        for g in t.get("genres") or []:
            genres[g] = genres.get(g, 0) + 1
    if len(genres) > 1:
        genre = q.get("genre") if q.get("genre") in genres else ""
        groups.append({"key": "genre", "title": "Genre", "value": genre, "options": [{"value": "", "label": "Any genre"}] + [{"value": g, "label": f"{g} ({genres[g]})"} for g in sorted(genres, key=lambda g: -genres[g])]})
        some = [t for t in some if not genre or genre in (t.get("genres") or [])]
    orders = {"": ({"feats": "Most achievements", "played": "Most played", "loved": "Their order"}.get(what, "Latest first"), None, False), "rating": ("Highest rated", lambda t: t.get("score") or 0, True), "time": ("Most played", lambda t: t.get("hours") or 0, True),
              "title": ("A to Z", lambda t: norm_title(t["title"]), False), "year": ("Newest release", lambda t: t.get("year") or 0, True)}
    needs = {"rating": "score", "time": "hours", "year": "year"}
    orders = {k: v for k, v in orders.items() if k not in needs or (k, what) != ("time", "played") and any(t.get(needs[k]) for t in all_)}
    sort = q.get("sort") if q.get("sort") in orders else ""
    groups.append({"key": "sort", "title": "Order", "value": sort, "options": [{"value": k, "label": v[0]} for k, v in orders.items()]})
    if orders[sort][1]:
        some = sorted(some, key=orders[sort][1], reverse=orders[sort][2])
    mine, name = W.Have(lib), got.get("name") or got.get("handle")

    def line(t):
        if what == "feats":
            return _of(t)
        if kind == "music":
            return {"sub": t.get("by") or ""}
        return {"sub": S._line(_hours(t.get("hours")), (day := _day(t.get("day"))) and f"Finished {day}") or (names.get(t.get("state")) if kind and t.get("state") != "completed" else "") or S._line(t.get("by"), t.get("year")) or ("" if kind else S.ONE.get(t.get("kind"), "")),
                "progress": t["seen"] / t["of"] if t.get("of") and 0 < (t.get("seen") or 0) < t["of"] else 0}
    n = len(some)
    return {"title": f"{S.MANY[kind].capitalize()} of {name}" if kind else f"{PARTS[what]}, {name}", "note": f"{n:,} {('song' if kind == 'music' else 'title') + ('' if n == 1 else 's')}", "shape": "square" if kind == "music" else "tall", "groups": groups, "search": True,
            "tiles": [S._clean({**_title(t, mine, key), "given": t.get("score"), **line(t)}) for t in some[(page - 1) * limit:till * limit]], "more": n > till * limit}


def theirs(q, lib):
    """One title as somebody else has it: what they gave it, how far they are, and what they unlocked in it. Beside it, what you say about it."""
    key, m = q.get("key") or "", KEY.fullmatch(q.get("key") or "")
    try:
        if not m:
            raise LookupError
        got = online._ask("GET", "title?" + urllib.parse.urlencode({"handle": m[1], "title": q.get("title") or "", **({"key": m[2]} if m[2] else {})}), missing=LookupError, wait=WAIT)
    except LookupError:
        return {"error": "This title is not on the profile any more."}
    except RuntimeError as e:
        return {"error": str(e)}
    t, name, have = got["title"], got.get("name") or got["handle"], W.Have(lib)
    here, kind = _title(t, have), t.get("kind") or ""
    own = next((i for i in lib["items"] if i["id"] == here.get("id")), None)
    names, facts = STATE.get(kind, {}), []

    def fact(label, value, of=""):
        if value:
            facts.append({"label": label, "value": str(value), "text": of})
    fact("Rating", t.get("score") and f"{t['score']:g}", "of 10")
    fact("State", names.get(t.get("state")))
    fact("Finished", _day(t.get("day")))
    fact("Played", _hours(t.get("hours")))
    fact("Chapters" if kind in ("manga", "book") else "Episodes", t.get("seen") and f"{t['seen']:,}", f"of {t['of']:,}" if t.get("of") else "")
    fact("Achievements", t.get("total") and f"{t['done']:,}", f"of {t['total']:,}" if t.get("total") else "")
    you = S._line(own.get("rating") and f"you gave it {own['rating']:g}", (names.get(own["status"]) or "").lower(), own["medium"] == "game" and S._hours(own) and _hours(round(S._hours(own), 1))) if own else ""
    link = t.get("url") or ""
    every = [{"title": x["title"], "text": x.get("text") or "", "icon": x.get("icon") or "", "share": x.get("share") or 0, "done": True, "when": _day(x.get("day"))} for x in (t.get("all") or t.get("best") or [])]
    return S._clean({"name": name, "pic": _face(got.get("face")), "title": t["title"], "kind": kind, "meta": S._line(t.get("year"), S.ONE.get(kind), t.get("by"), ", ".join((t.get("genres") or [])[:3])), "poster": t.get("poster"), "back": t.get("back"), "facts": facts, "part": t["done"] / t["total"] if t.get("total") else 0,
                     "feats": every, "done": t.get("done") or 0, "you": you and f"In your library: {you}." or ("It is in your library too." if own else "It is not in your library."), "own": S._clean({k: v for k, v in here.items() if k != "link"}) if here.get("id") or here.get("key") else None, "site": link,
                     "link": f"{accounts.DOOR}/u/{m[1]}" + (f"/{m[2]}" if m[2] else "") + "?" + urllib.parse.urlencode({"title": q.get("title") or ""})})


def page(q, lib):
    """Somebody's profile as the window draws it."""
    key = q.get("key") or ""
    try:
        p = _get(key)
    except LookupError:
        return {"error": GONE}
    except RuntimeError as e:
        return {"error": str(e)}
    have, parts, secret, name = W.Have(lib), [], KEY.fullmatch(key)[2], p.get("name") or p["handle"]

    def row(title, some, line, shape="tall", of="", sort=""):
        tiles = [S._clean({**_title(t, have, key), "given": t.get("score"), **line(t)}) for t in some or []]
        lists = p.get("lists") or {}
        if of == "played" and of not in lists:                      # all of them are on this row; the list of games has them too, with every other one
            of, sort = "game", "time"
        n = lists.get(of) or 0
        if tiles:
            parts.append({"kind": "row", "row": S._clean({"title": title, "note": f"{n:,}" if of in ORDER and not sort else "", "shape": shape, "tiles": tiles, "more": S.ask(src="person", key=key, of=of, kind=of if of in ORDER else "", sort=sort) if n > min(len(tiles), 6) else ""})})

    def bars(title, some):
        if some:
            most = max(g["n"] for g in some)
            parts.append({"kind": "bars", "title": title, "figures": [{"label": g["label"], "n": g["n"], "share": round(g["n"] / most, 3)} for g in some]})
    kind = lambda t: {"sub": t.get("sub") or S.ONE.get(t.get("kind")) or ""}
    make = {
        "numbers": lambda: p.get("numbers") and parts.append({"kind": "numbers", "figures": p["numbers"]}),
        "loved": lambda: row("Loved most", p.get("loved"), kind, of="loved"),
        "lists": lambda: [row(S.MANY[k].capitalize(), (p.get("shelves") or {}).get(k), lambda t: {"sub": t.get("by") if t["kind"] == "music" else _hours(t.get("hours")) or str(t.get("year") or "")}, "square" if k == "music" else "tall", of=k) for k in ORDER],
        "played": lambda: row("Most played", p.get("played"), lambda t: {"sub": _hours(t.get("hours")), "wide": t.get("back") or t.get("poster")}, "wide", of="played"),
        "rarest": lambda: p.get("rarest") and parts.append({"kind": "rarest", "title": "Rarest achievements", "tiles": [S._clean({"title": t["title"], "sub": t.get("game"), "poster": t.get("icon"), "meta": f"{t['share']:g}%", "theirs": S.ask(key=key, title=t["ref"]) if t.get("ref") else None}) for t in p["rarest"]]}),
        "feats": lambda: row("Achievements by game", p.get("feats"), _of, of="feats"),
        "rates": lambda: p.get("rates") and parts.append({"kind": "rates", "title": f"How {name} rates", "hist": p["rates"]["hist"], "average": p["rates"]["average"], "count": p["rates"]["count"]}),
        "genres": lambda: bars("Watches most", p.get("genres")),
        "rated": lambda: [row(f"Best rated {what}", (p.get("rated") or {}).get(k), kind, of=k, sort="rating") for k, what in (("movie", "films"), ("tv", "series"), ("anime", "anime"), ("game", "games"), ("book", "books"), ("manga", "manga"))],
        "lately": lambda: row("Lately", p.get("lately"), lambda t: {"sub": f"Finished {day}" if (day := _day(t.get("day"))) else t.get("sub")}, of="lately"),
        "plan": lambda: row("Wants to get to", p.get("plan"), lambda t: {"sub": str(t.get("year") or "")}, of="plan"),
        "langs": lambda: bars("Languages, in XP", p.get("langs")),
    }
    for k in p.get("order") or make:
        if k in make:
            make[k]()
    way = p["handle"] + (f"/{secret}" if secret else "")
    return {"name": name, "bio": p.get("about") or "", "art": _face(p.get("wide")) or p.get("back") or "", "pic": _face(p.get("face")), "line": f"@{p['handle']}", "parts": parts, "link": f"{accounts.DOOR}/u/{way}",
            "report": f"{accounts.DOOR}/report?" + urllib.parse.urlencode({"handle": p["handle"], **({"key": secret} if secret else {})}), "own": bool(online.signed_in() and p["handle"] == online.page()["handle"])}
