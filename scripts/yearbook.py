"""Your year: what belongs to one year, and the pages that tell it at the end.

Sites know totals ("120 hours in this game"), hardly ever when. So `note` writes down, at most once a day and only when it grew, how far everything
is, and what belongs to a year is the difference between two notes (data/years.json). Nothing here is made up: what no site and no note can date is
left out, and a day on which more was finished than fits into a day is a list somebody brought in. It waits until you say whether it counts.
"""
from __future__ import annotations

import re
import threading
from collections import Counter, defaultdict
from datetime import date, datetime, timedelta

import shelves as S
import world as W
from core import DATA, load_json, save_json

FILE = DATA / "years.json"
LOCK = threading.RLock()
WHAT = ("movie", "tv", "anime", "game", "manga", "book")
UNITS = {"episodes": "e", "chapters": "e", "xp": "x"}
MANY, HOURS, LEAP = 8, 20, 40              # titles a day, hours of film a day, episodes of one title a day: more than that is a list, not a day
MONTHS = ("January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December")
SHAPE = re.compile(r"\d{4}-\d\d-\d\d")


def load():
    d = load_json(FILE, None) or {}
    return {"last": d.get("last") or "", "known": d.get("known") or {}, "in": d.get("in") or {}, "say": d.get("say") or {}}


# ------------------------------------------------------------------ writing down how far everything is

def _how_far(it):
    """{letter: how much}: h hours played, e episodes or chapters, x points in a language."""
    p, out = it.get("progress") or {}, {}
    if it["medium"] == "game" and S._hours(it):
        out["h"] = round(float(S._hours(it)), 1)
    if p.get("done") and (it["medium"] == "learning" or p.get("unit") in UNITS):
        out["x" if it["medium"] == "learning" else "e"] = p["done"]
    return out


def _finder(book):
    """The notes of a title. A site that joins later can give it another id, so its other names count too."""
    by = {}
    for k, e in book.items():
        for n in e.get("k") or []:
            by.setdefault(n, k)
    return lambda it: book.get(it["id"]) or next((book[by[n]] for n in it.get("keys") or [] if n in by), None)


def note(lib, today=None):
    """Called whenever the library was built. True when there was something to write down."""
    day = (today or date.today()).isoformat()
    with LOCK:
        led = load()
        book, known, dirty = led["in"], led["known"], led["last"] != day
        find = _finder(book)
        before = min(led["last"] or day, (date.fromisoformat(day) - timedelta(days=1)).isoformat())
        for it in lib["items"]:
            far, done = _how_far(it), it["status"] == "completed" and it["medium"] in WHAT
            if not far and not done:
                continue
            e = find(it)
            # The first look at a site only says how things stand. What a site you had already brings later is new.
            old = all(known.get(s["name"], day) == day for s in it.get("sources") or [])
            if e is None:
                names = it.get("keys") or []
                e = book[it["id"]] = {"k": ([n for n in names if not n.startswith("t:")] or names)[:6]}
                dirty = True
            for k, n in far.items():
                was = e.setdefault(k, {})
                if not was and not old:
                    was[before] = 0
                if not was or n > max(was.values()):
                    was[day] = n
                    dirty = True
            if done and not e.get("s"):
                e["s"] = {day: 0 if old else 1}
                dirty = True
        for s in lib.get("sources") or []:
            if s.get("count") and s["name"] not in known:
                known[s["name"]] = day
                dirty = True
        if dirty:
            save_json(FILE, {"v": 1, **led, "last": day})
        return dirty


def entries():
    """For online sync: every note by itself. Two PCs write down the same totals, so putting both together gives the same as one."""
    led = load()
    for k, e in led["in"].items():
        for w, v in e.items():
            if w == "k":
                yield (k, "k", ""), v, 0
            else:
                for d, n in v.items():
                    yield (k, w, d), n, d
    for d, v in led["say"].items():
        yield ("", "say", d), v, 0


def take(rows):
    """What online sync brought: {(title, letter, day): value}."""
    with LOCK:
        led, book, say = load(), {}, {}
        for (k, w, d), v in rows.items():
            if w == "say" and SHAPE.fullmatch(d) and isinstance(v, bool):
                say[d] = v
            elif k and w == "k" and isinstance(v, list):
                book.setdefault(k, {})["k"] = [str(n) for n in v][:8]
            elif k and w in ("h", "e", "x", "s") and SHAPE.fullmatch(d) and isinstance(v, (int, float)) and not isinstance(v, bool):
                book.setdefault(k, {}).setdefault(w, {})[d] = v
        if book != led["in"] or say != led["say"]:
            save_json(FILE, {"v": 1, **led, "in": book, "say": say})


# ------------------------------------------------------------------ one year out of it

def _grew(notes, y):
    """[(day, how much more)] in this year."""
    days, a, b = sorted(notes or {}), f"{y}-01-01", f"{y}-12-31"
    was, out = None, []
    for d in days:
        n = notes[d]
        if was is not None and a <= d <= b and n > was:
            out.append((d, n - was))
        was = n if was is None else max(was, n)
    return out


def _day(it, e):
    """The day it was finished, or None: from a site or yourself first, else the day Otium saw it."""
    d = ((it.get("dates") or {}).get("finished") or "")[:10]
    if SHAPE.fullmatch(d):
        return d
    s = (e or {}).get("s") or {}
    first = min(s, default=None)
    return first if first and s[first] else None


def _minutes(it):
    try:
        return int(float((it.get("extra") or {}).get("runtime_min") or 0))
    except (TypeError, ValueError):
        return 0


def finished(items, led=None):
    """({day: titles finished}, the days that are a list somebody brought in)."""
    led = led or load()
    find, by = _finder(led["in"]), defaultdict(list)
    for it in items:
        if it["medium"] in WHAT and it["status"] == "completed" and not it.get("hidden"):
            d = _day(it, find(it))
            if d:
                by[d].append(it)
    lists = {d for d, all_ in by.items() if len(all_) >= MANY or sum(_minutes(i) for i in all_ if i["medium"] == "movie") > HOURS * 60}
    return by, lists


def count(items, y):
    """{kind: how many were finished in this year}, without the lists nobody spoke for."""
    led = load()
    by, lists = finished(items, led)
    return Counter(i["medium"] for d, all_ in by.items() if d.startswith(str(y)) and (d not in lists or led["say"].get(d)) for i in all_)


def _liked(it):
    try:
        return datetime.strptime((it.get("extra") or {}).get("liked_added") or "", "%b %d, %Y").date().isoformat()
    except ValueError:
        return None


def _plain(d, year=False):
    x = date.fromisoformat(d)
    return f"{x.day} {MONTHS[x.month - 1]}" + (f" {x.year}" if year else "")


def _n(n, one, many=None):
    return f"{n:,} {one if n == 1 else many or one + 's'}"


def _and(all_):
    all_ = [a for a in all_ if a]
    return all_[0] if len(all_) == 1 else ", ".join(all_[:-1]) + " and " + all_[-1] if all_ else ""


NAMES = {"movie": ("film",), "tv": ("series", "series"), "anime": ("anime", "anime"), "game": ("game",), "manga": ("manga", "manga"), "book": ("book",)}


def _public(it):
    ex = it.get("extra") or {}
    n = ex.get("tmdb_score") or (ex.get("public_score") or 0) / 10 or ex.get("steam_score")
    return float(n) if n else None


def gather(lib, y, today=None):
    """All facts of one year, as plain numbers and titles. The pages and the pictures are made from these alone."""
    today = today or date.today()
    led, items, yy = load(), [i for i in lib["items"] if not i.get("hidden")], str(y)
    find = _finder(led["in"])
    by, lists = finished(items, led)
    ours = {d: v for d, v in by.items() if d.startswith(yy) and d <= today.isoformat()}
    waits = sorted(d for d in ours if d in lists and d not in led["say"])
    real = {d: v for d, v in ours.items() if d not in lists}
    done = [i for d, v in ours.items() if d not in lists or led["say"].get(d) for i in v]
    months, days = [Counter() for _ in range(12)], Counter()

    def put(d, what, n):
        months[int(d[5:7]) - 1][what] += n
        days[d] += 1
    for d, v in real.items():
        put(d, "done", len(v))
    hours, eps, xp, watched = {}, {}, {}, 0
    for it in items:
        e = find(it)
        if not e or S.tool(it):
            continue
        for letter, into, what in (("h", hours, "hours"), ("e", eps, "episodes"), ("x", xp, "xp")):
            for d, n in _grew(e.get(letter), y):
                if letter == "e" and n > LEAP:                  # a whole series ticked off at once says nothing about the year
                    continue
                into[it["id"]] = into.get(it["id"], 0) + n
                put(d, what, n)
                if letter == "e" and it["medium"] in ("tv", "anime"):
                    watched += n * _minutes(it)
    watched += sum(_minutes(i) for i in done if i["medium"] == "movie")
    songs = [(d, i) for i in items if i["medium"] == "music" for d in [_liked(i)] if d and d.startswith(yy)]
    for d, _ in songs:
        put(d, "songs", 1)
    top = sorted((i for i in items if i["medium"] == "music" and (i["extra"] or {}).get(f"rank:top-{y}")), key=lambda i: i["extra"][f"rank:top-{y}"])
    got = [i for i in items if i["medium"] == "game" and i["status"] != "planned" and not S.tool(i) and ((i.get("dates") or {}).get("added") or "").startswith(yy)]
    first_note = min((d for e in led["in"].values() for w, v in e.items() if w != "k" for d in v), default=None)
    return {"year": y, "at": {i["id"]: i for i in items}, "real": real, "done": done, "lists": [(d, ours[d]) for d in sorted(ours) if d in lists], "waits": waits, "say": led["say"],
            "months": months, "days": days, "hours": hours, "episodes": eps, "xp": xp, "minutes": watched, "songs": songs, "top": top, "got": got, "since": first_note}


def years(lib, today=None):
    """The years there is something to say about, newest first."""
    today = today or date.today()
    items = [i for i in lib["items"] if not i.get("hidden")]
    by, _ = finished(items)
    n = Counter(int(d[:4]) for d, v in by.items() for _ in v)
    n.update(int(d[:4]) for i in items if i["medium"] == "music" for d in [_liked(i)] if d)
    return sorted({today.year, *(y for y, k in n.items() if k >= 5 and 1950 < y <= today.year)}, reverse=True)


# ------------------------------------------------------------------ the page

def _tile(it, sub=None):
    return S.slim(S.from_item(it, sub=sub) if sub else S.from_item(it))


def _best(f):
    return sorted((i for i in f["done"] if i.get("rating")), key=lambda i: (-i["rating"], -(_public(i) or 0)))


def _genres(f):
    n = Counter(g for i in f["done"] for g in W.canon(i.get("genres")))
    return n.most_common(6)


def _artists(songs):
    return Counter(a for i in songs for a in (i.get("creator") or "").split(", ") if a).most_common(5)


def figures(f):
    n = Counter(i["medium"] for i in f["done"])
    all_ = [("Films", n["movie"]), ("Series and anime", n["tv"] + n["anime"]), ("Episodes", sum(v for k, v in f["episodes"].items() if f["at"][k]["medium"] in ("tv", "anime"))),
            ("Hours in games", round(sum(f["hours"].values()))), ("Games finished", n["game"]), ("Books and manga", n["book"] + n["manga"]), ("Songs kept", len(f["songs"])),
            ("XP in languages", round(sum(f["xp"].values()))), ("Games added", len(f["got"]))]
    one = {"Films": "Film", "Episodes": "Episode", "Hours in games": "Hour in games", "Games finished": "Game finished", "Songs kept": "Song kept", "Games added": "Game added"}
    return [{"label": one.get(a, a) if b == 1 else a, "n": b} for a, b in all_ if b]


def page(lib, y=None, today=None):
    today = today or date.today()
    all_ = years(lib, today)
    wish = int(y) if re.fullmatch(r"(?:19|20)\d\d", str(y or "")) else None
    f = gather(lib, wish or today.year, today)
    if not wish and today.month == 1 and today.year - 1 in all_ and not figures(f):      # in January everybody looks back, until the new year has something in it
        f = gather(lib, today.year - 1, today)
    y = f["year"]
    all_ = sorted({*all_, y}, reverse=True)
    at, now = f["at"], y == today.year
    order = [(d, i) for d in sorted(f["real"]) for i in f["real"][d]]
    played = sorted(f["hours"], key=lambda k: -f["hours"][k])
    busiest = max((sum(1 for d in f["days"] if int(d[5:7]) == m + 1) for m in range(12)), default=0)
    months = [{"label": MONTHS[m][:3], "n": sum(1 for d in f["days"] if int(d[5:7]) == m + 1), "note": _and([_n(c["done"], "title") + " finished" if c["done"] else "", _n(round(c["episodes"]), "episode") if c["episodes"] else "",
               _n(round(c["hours"]), "hour") + " in games" if round(c["hours"]) else "", _n(c["songs"], "song") + " kept" if c["songs"] else "", f"{round(c['xp']):,} XP" if c["xp"] else ""])} for m, c in enumerate(f["months"])]
    for m in months:
        m["share"] = round(m["n"] / busiest, 3) if busiest else 0
    rows = [S.row("Finished, one after the other", _n(len(order), "title"), "tall", [_tile(i, _plain(d)) for d, i in order], n=120),
            S.row("Your best of the year", "", "tall", [_tile(i, f"You gave it {i['rating']:g}") for i in _best(f)] if len(f["done"]) >= 3 else [], n=20),
            S.row("Played most", "", "tall", [_tile(at[k], f"{f['hours'][k]:,.0f} h" if f["hours"][k] >= 10 else f"{f['hours'][k]:.1f} h") for k in played], n=20),
            S.row(f"Your top songs of {y}", "Spotify's own list", "square", [_tile(i, f"Number {n}") for n, i in enumerate(f["top"], 1)], n=30),
            S.row("Songs you kept", _n(len(f["songs"]), "song"), "square", [_tile(i, _plain(d)) for d, i in sorted(f["songs"], key=lambda x: x[0], reverse=True)], n=40)]
    said = []
    if f["since"] and f["since"][:4] == str(y):
        said.append(f"Hours, episodes and XP are counted since {_plain(f['since'])}.")
    elif not f["since"] or f["since"] > f"{y}-12-31":
        said.append("Otium was not counting yet. This is what your sites have a date for; hours, episodes and XP only have totals.")
    top = max((n for _, n in _genres(f)), default=1)
    return {"year": y, "years": all_, "now": now, "note": " ".join(said), "figures": figures(f), "months": months, "rows": [r for r in rows if r],
            "genres": [{"label": g, "n": n, "share": round(n / top, 3)} for g, n in _genres(f)] if len(f["done"]) >= 3 else [],     # of one or two titles it says nothing
            "lists": [{"id": d, "title": _plain(d, True), "n": len(v), "in": f["say"].get(d) is True, "asked": d in f["say"], "note": _and([_n(k, *NAMES[m]) for m, k in Counter(i["medium"] for i in v).most_common()])} for d, v in f["lists"]],
            "art": S.scene(_best(f) or f["done"] or [at[k] for k in played]), "slides": slides(f, now)}


def act(b, lib):
    if b.get("op") != "say" or not SHAPE.fullmatch(b.get("id") or ""):
        raise ValueError("unknown action")
    with LOCK:
        led = load()
        led["say"][b["id"]] = b.get("on") is True
        save_json(FILE, {"v": 1, **led})
    return {"ok": True}


# ------------------------------------------------------------------ the pages at the end of the year

def _hours_said(minutes):
    h = round(minutes / 60)
    return f"{_n(h, 'hour')}" + (f", or {h / 24:.0f} whole days" if h >= 72 else "")


def slides(f, now=False):
    """[{kind, small, big, line, tiles, bars}]: one thought a page. A page nobody has the facts for is not there."""
    y, at, out = f["year"], f["at"], []

    def add(kind, small, big, line="", tiles=None, bars=None):
        out.append({k: v for k, v in {"kind": kind, "small": small, "big": big, "line": line, "tiles": tiles, "bars": bars}.items() if v})
    n = Counter(i["medium"] for i in f["done"])
    order = [(d, i) for d in sorted(f["real"]) for i in f["real"][d]]
    best = _best(f)
    if len(f["done"]) >= 3:
        kinds = [(m, k) for m, k in n.most_common()]
        m, k = kinds[0]
        line = _and([_n(b, *NAMES[a]) for a, b in kinds[1:]])
        add("wall", "You finished", _n(k, *NAMES[m]), " ".join(filter(None, [f"Plus {line}." if line else "", f"That is {_hours_said(f['minutes'])} in front of a screen." if f["minutes"] >= 600 else ""])),
            [_tile(i) for i in sorted(f["done"], key=lambda i: -(i.get("rating") or 0))[:40]])
    if len(order) >= 4 and order[0][1]["id"] != order[-1][1]["id"]:
        (a, i), (b, j) = order[0], order[-1]
        add("pair", "It began with", i["title"], f"On {_plain(a)}. {'The latest was' if now else 'It ended with'} {j['title']}, on {_plain(b)}.", [_tile(i, _plain(a)), _tile(j, _plain(b))])
    active = Counter(int(d[5:7]) - 1 for d in f["days"])
    if len(f["days"]) >= 12 and len(active) >= 3:
        m, k = active.most_common(1)[0]
        c = f["months"][m]
        what = _and([_n(c["done"], "title") + " finished" if c["done"] else "", _n(round(c["episodes"]), "episode") if c["episodes"] else "", _n(round(c["hours"]), "hour") + " in games" if round(c["hours"]) else "", _n(c["songs"], "song") + " kept" if c["songs"] else ""])
        add("months", "Your fullest month", MONTHS[m], f"{what}. Something happened on {_n(len(f['days']), 'day')} of the year.",
            bars=[{"label": MONTHS[x][:1], "n": active[x], "share": round(active[x] / k, 3)} for x in range(12)])
    if len(best) >= 3 and best[0]["rating"] >= 7:
        i = best[0]
        same = [j for j in best if j["rating"] == i["rating"]]
        add("best", "Nothing was better than", i["title"], f"You gave it {i['rating']:g} of 10" + (f", and the same to {_and([j['title'] for j in same[1:4]])}." if 1 < len(same) <= 4 else f", as you did {len(same) - 1} others." if len(same) > 4 else "."), [_tile(j, f"{j['rating']:g}") for j in best[:5]])
    odd = max(((abs(i["rating"] - _public(i)), i) for i in best if _public(i)), key=lambda x: x[0], default=None)
    if odd and odd[0] >= 2.5:
        i = odd[1]
        up = i["rating"] > _public(i)
        add("odd", "Nobody loved it like you" if up else "Everybody was wrong about", i["title"], f"You gave it {i['rating']:g}. Everybody else says {_public(i):.1f}.", [_tile(i)],
            [{"label": "You", "n": i["rating"]}, {"label": "Everybody", "n": round(_public(i), 1)}])
    g = _genres(f)
    if g and g[0][1] >= 3:
        add("bars", "What you went back to", g[0][0], f"{g[0][1]} of the {len(f['done'])} titles you finished.", bars=[{"label": a, "n": b, "share": round(b / g[0][1], 3)} for a, b in g])
    if sum(f["hours"].values()) >= 5:
        k = sorted(f["hours"], key=lambda k: -f["hours"][k])
        add("play", "You played", _n(round(sum(f["hours"].values())), "hour"), f"{f['hours'][k[0]]:,.0f} of them in {at[k[0]]['title']}." if len(k) > 1 else f"All of them in {at[k[0]]['title']}.", [_tile(at[x], f"{f['hours'][x]:,.0f} h") for x in k[:5]])
    if f["top"] or len(f["songs"]) >= 5:
        t = f["top"]
        a = _artists(t or [i for _, i in f["songs"]])
        kept = f"You kept {_n(len(f['songs']), 'new song')}." if f["songs"] else ""
        if t:
            add("music", "Your song of the year", t[0]["title"], " ".join(filter(None, [f"By {t[0]['creator']}." if t[0].get("creator") else "", f"{a[0][0]} has {a[0][1]} of your top {len(t)}, more than anybody else." if a and a[0][1] > 1 else "", kept])), [_tile(i) for i in t[:5]])
        else:
            add("music", "New in your music", _n(len(f["songs"]), "song"), f"Most of them by {a[0][0]}." if a and a[0][1] > 1 else "", [_tile(i) for _, i in sorted(f["songs"], key=lambda x: x[0], reverse=True)[:5]])
    if sum(f["xp"].values()) >= 100:
        k = sorted(f["xp"], key=lambda k: -f["xp"][k])
        streak = max((at[x]["extra"].get("streak_days") or 0 for x in k), default=0)
        add("bars", "You learned", at[k[0]]["title"], f"{round(sum(f['xp'].values())):,} XP" + (f" in {len(k)} languages" if len(k) > 1 else "") + (f", and {streak:,} days without a break." if streak >= 7 and now else "."),
            bars=[{"label": at[x]["title"], "n": round(f["xp"][x]), "share": round(f["xp"][x] / f["xp"][k[0]], 3)} for x in k[:6]])
    if len(out) < 3:                                 # two thoughts are no story
        return []
    face = [_tile(i) for i in (best or f["done"])[:3]] or [_tile(at[k]) for k in sorted(f["hours"], key=lambda k: -f["hours"][k])[:3]] or [_tile(i) for i in f["top"][:3]]
    out.insert(0, {"kind": "cover", "small": "So far" if now else "Looking back", "big": str(y), "line": "Everything you watched, played, read, heard and learned.", "tiles": face})
    out.append({"kind": "end", "small": "So far" if now else "That was", "big": str(y), "tiles": face, "bars": [{"label": x["label"], "n": x["n"]} for x in figures(f)[:6]]})
    return out
