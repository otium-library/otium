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


def _title(t, have):
    """A title on somebody's profile: with a page here if Otium knows its number, otherwise with the address they gave."""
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
    return out


def _day(day):
    try:
        d = time.strptime(day or "", "%Y-%m-%d")
    except ValueError:
        return ""
    return f"{d.tm_mday} {time.strftime('%B', d)}" + (f" {d.tm_year}" if d.tm_year != time.localtime().tm_year else "")


def _hours(x):
    return "" if not x else "1 hour" if x == 1 else f"{x:g} hours" if x < 10 else f"{x:,.0f} hours"


def page(q, lib):
    """Somebody's profile as the window draws it."""
    key = q.get("key") or ""
    try:
        p = _get(key)
    except LookupError:
        return {"error": "There is no profile here any more, or its owner has not made it public. If somebody sent you a link, ask them for a new one."}
    except RuntimeError as e:
        return {"error": str(e)}
    have, parts, secret, name = W.Have(lib), [], KEY.fullmatch(key)[2], p.get("name") or p["handle"]

    def row(title, some, line, shape="tall"):
        tiles = [S._clean({**_title(t, have), "given": t.get("score"), **line(t)}) for t in some or []]
        if tiles:
            parts.append({"kind": "row", "row": S._clean({"title": title, "shape": shape, "tiles": tiles})})

    def bars(title, some):
        if some:
            most = max(g["n"] for g in some)
            parts.append({"kind": "bars", "title": title, "figures": [{"label": g["label"], "n": g["n"], "share": round(g["n"] / most, 3)} for g in some]})
    kind = lambda t: {"sub": t.get("sub") or S.ONE.get(t.get("kind")) or ""}
    make = {
        "numbers": lambda: p.get("numbers") and parts.append({"kind": "numbers", "figures": p["numbers"]}),
        "loved": lambda: row("Loved most", p.get("loved"), kind),
        "played": lambda: row("Most played", p.get("played"), lambda t: {"sub": _hours(t.get("hours")), "wide": t.get("back") or t.get("poster")}, "wide"),
        "rarest": lambda: p.get("rarest") and parts.append({"kind": "rarest", "title": "Rarest achievements", "tiles": [S._clean({"title": t["title"], "sub": t.get("game"), "poster": t.get("icon"), "meta": f"{t['share']:g}%"}) for t in p["rarest"]]}),
        "feats": lambda: row("Achievements by game", p.get("feats"), lambda t: {"sub": f"All {t['total']:,}" if t["done"] == t["total"] else f"{t['done']:,} of {t['total']:,}", "progress": t["done"] / t["total"]}),
        "rates": lambda: p.get("rates") and parts.append({"kind": "rates", "title": f"How {name} rates", "hist": p["rates"]["hist"], "average": p["rates"]["average"], "count": p["rates"]["count"]}),
        "genres": lambda: bars("Watches most", p.get("genres")),
        "rated": lambda: [row(f"Best rated {what}", (p.get("rated") or {}).get(k), kind) for k, what in (("movie", "films"), ("tv", "series"), ("anime", "anime"), ("game", "games"), ("book", "books"), ("manga", "manga"))],
        "lately": lambda: row("Lately", p.get("lately"), lambda t: {"sub": f"Finished {day}" if (day := _day(t.get("day"))) else t.get("sub")}),
        "plan": lambda: row("Wants to get to", p.get("plan"), lambda t: {"sub": str(t.get("year") or "")}),
        "langs": lambda: bars("Languages, in XP", p.get("langs")),
    }
    for k in p.get("order") or make:
        if k in make:
            make[k]()
    way = p["handle"] + (f"/{secret}" if secret else "")
    return {"name": name, "bio": p.get("about") or "", "art": _face(p.get("wide")) or p.get("back") or "", "pic": _face(p.get("face")), "line": f"@{p['handle']}", "parts": parts, "link": f"{accounts.DOOR}/u/{way}",
            "report": f"{accounts.DOOR}/report?" + urllib.parse.urlencode({"handle": p["handle"], **({"key": secret} if secret else {})}), "own": bool(online.signed_in() and p["handle"] == online.page()["handle"])}
