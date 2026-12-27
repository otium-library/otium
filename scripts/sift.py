"""The filters of the page that fills a tier list: who made it, who plays in it, genre, year, score, length, language and more.

Every catalogue knows something else, so a filter is only offered where it works. Whatever a catalogue cannot sort out by itself is sorted out
here, on what its cards say. A person or a studio is asked for by name (`people`), and brings all of their titles at once (`works`).
"""
from __future__ import annotations

import re
import time

import catalog
import filmbook
import shelves as S
import tunes
import world as W
from core import norm_title

MAKER = {"": "Made by", "movie": "Director", "tv": "Creator", "anime": "Studio or director", "manga": "Author", "game": "Developer", "book": "Author", "music": "Artist"}
SCORES = (9, 8, 7, 6)
LONG = {"0-90": "Under 90 minutes", "90-120": "90 minutes to 2 hours", "120-150": "2 to 2\u00bd hours", "150-": "Over 2\u00bd hours"}
FORMS = {"anime": {"TV": "Series", "MOVIE": "Film", "TV_SHORT": "Short series", "OVA": "Straight to video", "ONA": "Online series", "SPECIAL": "Special"}, "manga": {"MANGA": "Series", "ONE_SHOT": "One chapter"}}
ANI = ("Action", "Adventure", "Comedy", "Drama", "Fantasy", "Horror", "Mecha", "Music", "Mystery", "Psychological", "Romance", "Sci-Fi", "Slice of Life", "Sports", "Supernatural", "Thriller")
PLAY = ("Action", "Adventure", "Co-op", "Horror", "Multiplayer", "Mystery", "Platformer", "Puzzle", "RPG", "Racing", "Roguelike", "Shooter", "Simulation", "Souls-like", "Sports", "Story Rich", "Strategy", "Survival")
GENRES = {"movie": W.canon(W.G_MOVIE.values(), 99), "tv": W.canon(W.G_TV.values(), 99), "anime": W.canon(ANI, 99), "manga": W.canon(ANI, 99), "game": [g for g in PLAY if g in W.CANON.values()], "book": list(dict.fromkeys(W.SUBJECTS.values()))}
ORDER = {"popular": lambda c: -(c.get("votes") or 0), "best": lambda c: -(c.get("score") or 0) if (c.get("votes") or 0) > 200 else 0, "new": lambda c: -(c.get("year") or 0), "old": lambda c: c.get("year") or 9999, "title": lambda c: norm_title(c["title"])}
SIZE = 48
ENOUGH = 20                             # so many titles are looked for before an answer goes out, over a few pages if it has to be
KEPT: dict = {}                         # who -> (when, their titles)


def genres_of(c):
    """What the card says. Wikipedia has it only in its first sentence: "a 2010 science fiction heist film"."""
    if c.get("genres") or c.get("source") != "Wikipedia":
        return W.canon(c.get("genres"), 99) or c.get("genres") or []
    first = re.split(r"\b(?:film|series|novel|game|directed|written)\b", re.split(r"(?<=[a-z])\.\s", c.get("overview") or "")[0].lower().split(" is ", 1)[-1])[0]
    return list(dict.fromkeys(g for w, g in W.CANON.items() if re.search(rf"\b{re.escape(w)}\b", first)))


def years(text):
    """"1990-1999", "2010-", "-1980" or "2024" -> (from, to), either of them None."""
    m = re.fullmatch(r"(\d{4})?(-)?(\d{4})?", text or "")
    if not m or not (m[1] or m[3]):
        return None, None
    a, b = m[1] and int(m[1]), m[3] and int(m[3])
    return (a, a) if not m[2] else (b, a) if a and b and a > b else (a, b)


def read(q, kind, mine, typed, key):
    """What was asked for, without what does not work here."""
    can = offered(kind, mine, typed, q, key)
    f = {k: (q.get(k) or "").strip()[:200] for k in can}
    f["genre"] = [g for g in (f.get("genre") or "").split("|") if g][:6]
    f["years"], f["span"] = f.get("years") or "", years(f.get("years"))
    f["score"] = int(f["score"]) if (f.get("score") or "").isdigit() else 0
    if f.get("lang") not in catalog.TONGUES:
        f["lang"] = ""
    if f.get("long") not in LONG:
        f["long"] = ""
    if f.get("form") not in FORMS.get(kind, {}):
        f["form"] = ""
    f["who_name"], f["cast_name"] = (q.get("who_name") or "")[:80], (q.get("cast_name") or "")[:80]
    return f


def offered(kind, mine, typed, q, key):
    """The filters that work here, in the order they stand."""
    person = bool(q.get("who") or q.get("cast"))
    whole = not mine and not typed and not person           # the catalogue itself does the sorting out
    return [k for k, on in (("who", True), ("cast", kind in ("", "movie", "tv")), ("genre", kind != "music" or not typed and not person), ("years", kind != "music"), ("score", not mine and kind != "music"), ("rated", mine and kind != "music"),
                            ("status", mine and kind not in ("", "music")), ("long", kind == "movie" and whole and bool(key)), ("form", kind in FORMS and whole), ("lang", kind in ("movie", "tv") and not mine and (whole or bool(key))),
                            ("sort", not typed and (bool(kind) or mine or person) and not (kind == "music" and whole))) if on]


def active(f):
    return bool(f.get("who") or f.get("cast") or f["genre"] or f["years"] or f["score"] or any(f.get(k) for k in ("rated", "status", "long", "form", "lang")))


def fits(c, f, but=()):
    """A card or something of yours, against every filter it can be held to by what it says itself."""
    a, b = f["span"]
    if (a or b) and not (c.get("year") and (not a or c["year"] >= a) and (not b or c["year"] <= b)):
        return False
    if f["genre"] and "genre" not in but and not set(f["genre"]) <= set(genres_of(c)):
        return False
    if f["score"] and (c.get("score") or 0) < f["score"]:
        return False
    return not (f.get("lang") and "lang" not in but and c.get("lang") != f["lang"])


def mine_fits(i, f, songs):
    if f.get("status") and i.get("status") != f["status"]:
        return False
    r = f.get("rated")
    if r and (bool(i.get("rating")) if r == "none" else (i.get("rating") or 0) < float(r)):
        return False
    return fits({**i, "genres": tunes.of(i, songs)} if i["medium"] == "music" else i, f)


# ------------------------------------------------------------------ the filters as the window draws them

def groups(kind, mine, typed, q, f, key, items):
    """`how`: one (a list), many (several at once), who (a name is typed), years (decades, or from and to)."""
    out = []

    def add(k, title, how, options, value):
        out.append({"key": k, "title": title, "how": how, "value": value or "", "options": [{"value": a, "label": b} for a, b in options]})
    for k in offered(kind, mine, typed, q, key):
        if k == "who":
            add(k, MAKER[kind], "who", [(f["who"], f["who_name"])] if f["who"] else [], f["who"])
        elif k == "cast":
            add(k, "Actor", "who", [(f["cast"], f["cast_name"])] if f["cast"] else [], f["cast"])
        elif k == "genre":
            if mine:
                n, songs = {}, tunes.shelves() if kind == "music" else {}
                for i in items:
                    for g in tunes.of(i, songs) if i["medium"] == "music" else genres_of(i):
                        n[g] = n.get(g, 0) + 1
                names = [(g, f"{g} ({n[g]})") for g in sorted(n, key=lambda g: (-n[g], g))][:40]
            elif kind == "music":
                try:
                    names = [(g["name"], g["name"]) for g in catalog.music_genres()]
                except (RuntimeError, ValueError, KeyError):
                    names = []
            else:
                names = [(g, g) for g in sorted(GENRES[kind or "movie"])]
            if names or f["genre"]:
                add(k, "Genre", "one" if kind == "music" and not mine else "many", names, "|".join(f["genre"]))
        elif k == "years":
            add(k, "Year", "years", [(f"{d}-{d + 9}", f"{d}s") for d in catalog.DECADES], f["years"])
        elif k == "score":
            add(k, "Score", "one", [("", "Any score")] + [(str(n), f"{n} and up") for n in SCORES], str(f["score"] or ""))
        elif k == "rated":
            add(k, "Your rating", "one", [("", "Any rating")] + [(str(n), f"{n} and up" if n < 10 else "10") for n in (10, *SCORES)] + [("none", "Not rated yet")], f["rated"])
        elif k == "status":
            import pages
            have = [(s, n, sum(1 for i in items if i["status"] == s)) for s, n in pages.STATUS.get(kind, {}).items()]
            add(k, "Status", "one", [("", "Any status")] + [(s, f"{n} ({x})") for s, n, x in have if x], f["status"])
        elif k == "long":
            add(k, "Length", "one", [("", "Any length"), *LONG.items()], f["long"])
        elif k == "form":
            add(k, "Format", "one", [("", "Any format"), *FORMS[kind].items()], f["form"])
        elif k == "lang":
            add(k, "Language", "one", [("", "Any language"), *catalog.tongues()], f["lang"])
        elif k == "sort":
            names = orders(mine, f)
            add(k, "Order", "one", [(a, b) for a, (b, *_) in names.items()], f["sort"] if f["sort"] in names else next(iter(names)))
    return out


def orders(mine, f):
    if mine:
        return {"recent": ("Latest first", S.last, True), "rating": ("Your rating", lambda i: (i.get("rating") or 0, S.last(i)), True), "title": ("A to Z", ORDER["title"], False), "new": ("Newest release", ORDER["new"], False), "old": ("Oldest release", ORDER["old"], False)}
    if f.get("who") or f.get("cast"):
        first = {} if any((f.get(k) or "").startswith("wd:") for k in ("who", "cast")) else {"popular": ("Most popular", ORDER["popular"], False)}         # Wikipedia counts no votes
        return {**first, "new": ("Newest", ORDER["new"], False), "old": ("Oldest", ORDER["old"], False), "best": ("Highest rated", ORDER["best"], False), "title": ("A to Z", ORDER["title"], False)}
    return {k: (n,) for k, n in catalog.SORTS.items()}


def in_order(rows, mine, f):
    o = orders(mine, f)
    _, by, back = o[f.get("sort") if f.get("sort") in o else next(iter(o))]
    return sorted(rows, key=by, reverse=back)


# ------------------------------------------------------------------ somebody's name

SCREEN = re.compile(r"direct|film|act(or|ress)|screenwriter|producer|animator|television|comedian|show ?runner", re.I)


def _asked(fn):
    try:
        return fn()
    except (RuntimeError, ValueError, KeyError, TypeError, AttributeError):
        return []


def on_screen(text, role, key):
    if key:
        rows = [r for r in W.tmdb_get("search/person", key, query=text).get("results") or [] if not r.get("adult")]
        want = "Acting" if role == "cast" else "Directing"
        rows.sort(key=lambda r: (norm_title(r["name"]) != norm_title(text), r.get("known_for_department") != want, -(r.get("popularity") or 0)))
        return [(f"tmdb:{r['id']}", r["name"], ", ".join(x for x in (catalog.JOBS.get(r.get("known_for_department")), next((k.get("title") or k.get("name") for k in r.get("known_for") or []), None)) if x), f"https://image.tmdb.org/t/p/w185{r['profile_path']}" if r.get("profile_path") else "") for r in rows[:8]]
    job = "P106=Q33999|P106=Q10800557" if role == "cast" else "P106=Q2526255|P106=Q3455803|P106=Q578109"         # actors; directors and who makes series

    def named(what):                                         # by any part of the name; Q5: a human
        return [x["title"] for x in (filmbook._ask(filmbook.DATA, action="query", list="search", srsearch=f"{text} haswbstatement:P31=Q5 {what}", srlimit=25).get("query") or {}).get("search") or []]
    ids = list(dict.fromkeys(i for part in W._pmap(named, [f"haswbstatement:{job}", ""], 2) for i in part))[:50]
    d = filmbook._ask(filmbook.DATA, action="wbgetentities", ids="|".join(ids), props="labels|descriptions|sitelinks", languages="en|mul").get("entities") or {} if ids else {}
    label = {i: (names.get("en") or names.get("mul") or {}).get("value") for i in ids for names in [(d.get(i) or {}).get("labels") or {}]}          # "mul": spelled the same in every language
    rows = [(i, label[i], ((d[i].get("descriptions") or {}).get("en") or {}).get("value") or "", len(d[i].get("sitelinks") or {})) for i in ids if label[i]]
    rows = [p for p in rows if SCREEN.search(p[2])]
    rows.sort(key=lambda p: (norm_title(p[1]) != norm_title(text), -p[3]))       # in how many languages Wikipedia writes about somebody says how well known they are
    return [(f"wd:{i}", n, t[:70], "") for i, n, t, _ in rows[:8]]


def _drawn(text, kind):
    d = W.al_query("query($q:String){a:Page(perPage:4){studios(search:$q){id name}} b:Page(perPage:6){staff(search:$q,sort:SEARCH_MATCH){id name{full} image{medium} primaryOccupations}}}", {"q": text})
    who = [(f"staff:{s['id']}", s["name"]["full"], ", ".join((s.get("primaryOccupations") or [])[:2]), (s.get("image") or {}).get("medium") or "") for s in (d.get("b") or {}).get("staff") or []]
    return ([(f"studio:{s['id']}", s["name"], "Studio", "") for s in (d.get("a") or {}).get("studios") or []] if kind != "manga" else []) + who


def _makers(text):
    ids, _ = catalog.steam_ids(1, 25, term=text)
    n, near = {}, norm_title(text)
    for x in W.steam_items(ids):
        for d in (x.get("basic_info") or {}).get("developers") or []:
            if near in norm_title(d.get("name") or ""):
                n[d["name"]] = n.get(d["name"], 0) + 1
    return [(f"dev:{name}", name, "Developer", "") for name in sorted(n, key=lambda d: -n[d])[:6]]


def _writers(text):
    d = W._get("https://openlibrary.org/search/authors.json?" + catalog._q(q=text, limit=8), timeout=8, retries=0).get("docs") or []
    d.sort(key=lambda a: -(a.get("ratings_count") or 0))
    return [(f"ol:{a['key'].rsplit('/', 1)[-1]}", a["name"], ", ".join(x for x in ("Writer", a.get("top_work")) if x), f"https://covers.openlibrary.org/a/olid/{a['key'].rsplit('/', 1)[-1]}-M.jpg?default=false") for a in d]


def _artists(text):
    return [(f"deezer:{a['id']}", a["name"], f"Artist, {a['nb_fan']:,} listeners" if a.get("nb_fan") else "Artist", a.get("picture_medium") or "") for a in W.dz("search/artist?" + catalog._q(q=text, limit=8)).get("data") or []]


def people(text, kind, role, key):
    """Who may be meant by a few letters: [{value, label, text, url}]. Without a kind, everybody who makes anything."""
    text = (text or "").strip()[:80]
    if len(text) < 2:
        return []
    screen = lambda: on_screen(text, role, key)  # noqa: E731
    if role == "cast" or kind in ("movie", "tv"):
        asks = [screen]
    else:
        asks = {"anime": [lambda: _drawn(text, kind)], "manga": [lambda: _drawn(text, kind)], "game": [lambda: _makers(text)], "book": [lambda: _writers(text)], "music": [lambda: _artists(text)]}.get(kind) or \
               [screen, lambda: _drawn(text, kind), lambda: _makers(text), lambda: _writers(text), lambda: _artists(text)]
    found = W._pmap(_asked, asks, 5)
    words = norm_title(text).split()
    close = [[p for p in rows if all(w in norm_title(p[1]) for w in words)] for rows in found]
    found = close if any(close) else found                   # some catalogues also name who is like them
    if len(asks) > 1:                                        # the exact name first, then a few of each
        near = norm_title(text)
        found = [sorted((p for rows in found for p in (rows or [])[:3]), key=lambda p: norm_title(p[1]) != near)]
    return [{"value": v, "label": n, "text": t, "url": u} for v, n, t, u in (p for rows in found for p in rows or [])][:12]


# ------------------------------------------------------------------ all of their titles

def on_wikidata(qid, claims, kinds=("movie", "tv", "anime")):
    """What Wikidata links to somebody, as cards from Wikipedia. The first claim that brings a few is enough."""
    out, seen = [], set()
    for claim in claims:
        ids = [x["title"] for x in (filmbook._ask(filmbook.DATA, action="query", list="search", srsearch=f"haswbstatement:{claim}={qid}", srlimit=50).get("query") or {}).get("search") or []]
        titles = [n[1] for n in (filmbook.names(ids) if ids else {}).values() if n and n[1]]
        for part in W._pmap(lambda some: catalog._wiki(titles="|".join(some), redirects=1), [titles[i:i + 20] for i in range(0, len(titles), 20)], 3):
            for p in part or []:
                c = catalog.wiki_card(p)
                if c and c["poster"] and c["medium"] in kinds and c["key"] not in seen and (c["year"] or claim == "P57"):      # no year: an article about films, not a film
                    seen.add(c["key"])
                    out.append(c)
        if len(out) >= 3:                                    # a director's own films, not those that are about them
            break
    return out


def _credits(n, role, key):
    import people as P
    d = W.tmdb_get(f"person/{int(n)}/combined_credits", key)
    if role == "cast":
        rows = [r for r in d.get("cast") or [] if not set(r.get("genre_ids") or []) & P.TALK and not re.match(r"(him|her|them)?sel(f|ves)\b", r.get("character") or "", re.I)]
    else:
        crew = d.get("crew") or []
        rows = [r for r in crew if r.get("job") in ("Director", "Creator") or r.get("media_type") == "tv" and r.get("job") in P.CRAFT] or [r for r in crew if r.get("job") in P.CRAFT]
    return [W.tmdb_card(r) for r in rows]


def _staff(n):
    import people as P
    q = "query($i:Int,$p:Int){Staff(id:$i){staffMedia(sort:POPULARITY_DESC,page:$p,perPage:25){pageInfo{hasNextPage} edges{staffRole node{%s}}}}}" % W.AL_F
    rows = [e for d in W._pmap(lambda p: W.al_query(q, {"i": int(n), "p": p}), [1, 2, 3], 3) for e in (((d or {}).get("Staff") or {}).get("staffMedia") or {}).get("edges") or []]
    own = [e for e in rows if P.OWN.match(e.get("staffRole") or "")]
    return [W.al_card(e["node"]) for e in own or rows]


def _studio(n):
    q = "query($i:Int,$p:Int){Studio(id:$i){media(isMain:true,sort:POPULARITY_DESC,page:$p,perPage:25){nodes{%s}}}}" % W.AL_F
    return [W.al_card(m) for d in W._pmap(lambda p: W.al_query(q, {"i": int(n), "p": p}), [1, 2, 3, 4], 4) for m in (((d or {}).get("Studio") or {}).get("media") or {}).get("nodes") or []]


def _built(name):
    W.steam_tags()
    ids, _ = catalog.steam_ids(1, 100, developer=name)
    return [W.steam_card(x) for x in W.steam_items(ids) if x.get("name")]


def _written(n):
    if not re.fullmatch(r"OL\d+A", n):
        return []
    return [W.ol_card(b) for b in W._get("https://openlibrary.org/search.json?" + catalog._q(q=f"author_key:{n}", sort="readinglog", limit=100, fields=W.OL_F), timeout=20).get("docs") or []]


def _sung(n):
    """The most played ones, and what a search for the name brings: Deezer names only a few as "top" in some countries."""
    name = (W.dz(f"artist/{n}") or {}).get("name") or ""
    parts = W._pmap(lambda u: W.dz(u).get("data") or [], [f"artist/{n}/top?limit=100", "search/track?" + catalog._q(q=f'artist:"{name}"', limit=100)], 2)
    return [W.dz_card(t, fans=t.get("rank")) for part in parts for t in part if str((t.get("artist") or {}).get("id")) == n]


def works(who, role, key):
    """Everything of one person, studio or developer. Kept for a while, so that another filter answers at once."""
    if (old := KEPT.get((who, role, bool(key)))) and time.monotonic() - old[0] < 1800:
        return [dict(c) for c in old[1]]
    how, _, n = who.partition(":")
    if how not in ("deezer", "tmdb", "staff", "studio", "wd", "dev", "ol") or how == "tmdb" and not key or how in ("deezer", "tmdb", "staff", "studio") and not n.isdigit() or how == "wd" and not re.fullmatch(r"Q\d+", n):
        return []
    rows = {"tmdb": lambda: _credits(n, role, key), "wd": lambda: on_wikidata(n, ("P161",) if role == "cast" else ("P57", "P170", "P58")), "staff": lambda: _staff(n), "studio": lambda: _studio(n),
            "dev": lambda: _built(n), "ol": lambda: _written(n), "deezer": lambda: _sung(n)}[how]()
    got = list({c["key"]: c for c in rows if c and c.get("poster")}.values())
    if got:
        while len(KEPT) > 60:
            KEPT.pop(next(iter(KEPT)), None)
        KEPT[who, role, bool(key)] = time.monotonic(), got
    return [dict(c) for c in got]


def theirs(f, key):
    """The titles behind the names that were picked. A director and an actor together: only what both are in."""
    sets = [works(f[k], k, key) for k in ("who", "cast") if f.get(k)]
    if len(sets) < 2:
        return sets[0] if sets else []
    both = W.Have({"items": [{"id": c["key"], "medium": c["medium"], "title": c["title"], "year": c.get("year"), "ids": c.get("ids") or {}, "creator": c.get("creator"), "extra": {}} for c in sets[1]]})
    return [c for c in sets[0] if both.find(c)]


# ------------------------------------------------------------------ a whole catalogue

def browse(kind, f, page, key):
    """(titles, the last page that was read, whether there are more)."""
    a, b = f["span"]
    more_f = {k: v for k, v in {"genres": f["genre"], "from": a, "to": b, "score": f["score"], "long": f.get("long"), "form": f.get("form")}.items() if v}
    out, more, seen = [], False, set()
    but = ("lang",) if kind in ("anime", "manga") else ("genre", "lang")
    for _ in range(5):
        got, more = catalog.browse(kind, f["genre"][0] if f["genre"] else None, f.get("sort") or "popular", None, page, key, f.get("lang") or None, more_f)
        for c in got:
            if c["key"] not in seen and fits(c, f, but):
                seen.add(c["key"])
                out.append(c)
        if not more or len(out) >= ENOUGH:
            break
        page += 1
    return out, page, more


def across(kinds, f, key):
    """A few of every kind, when none is chosen: [(kind, titles)]."""
    ask = [k for k in kinds if k != "music" and set(f["genre"]) <= set(GENRES[k])]
    return [(k, (rows or [])[:12]) for k, rows in zip(ask, W._pmap(lambda k: _asked(lambda: browse(k, f, 1, key)[0]), ask, 6)) if rows]
