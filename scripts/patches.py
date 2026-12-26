"""News of the games you follow: updates, seasons, balance changes. Nothing is asked for a game until you follow it or open its page.

A game on Steam has its maker's own announcements there. A game for phones is looked up by its name in Apple's public catalogue, which says
what is new in the last version, and what Supercell writes about its games (Clash Royale, Clash of Clans and the others) is read from its own site.

What you follow is in data/personal.json (`prefs`, `follow`), so it is backed up and goes to your other PCs with online sync. What was read is in data/cache/patches.json.
"""
from __future__ import annotations

import html
import json
import re
import threading
import time
import urllib.parse
from datetime import datetime, timedelta, timezone

import me
import world as W
from core import DATA, load_json, norm_title, now_iso, save_json

FILE = DATA / "cache" / "patches.json"
LOCK, TURN = threading.Lock(), threading.Lock()
EVERY, MOST = 3 * 3600, 60                  # hours between two questions about one game, and how many games somebody can follow
STORE = "https://itunes.apple.com/"
CLAN = "https://clan.cloudflare.steamstatic.com/images"


# ------------------------------------------------------------------ where a game writes

def _phone(title):
    """The game in Apple's catalogue: the one with exactly this name, or with a season behind it ("Free Fire: Winterlands"). Never one that only sounds like it."""
    name, best = norm_title(title), None
    if not name:
        return None
    for x in W._get(STORE + "search?" + urllib.parse.urlencode({"term": title, "entity": "software", "limit": 10, "country": "us"}), timeout=12, retries=0).get("results") or []:
        called = x.get("trackName") or ""
        head = norm_title(re.split(r"\s*[:.\u00b7]\s*|\s+[-\u2013]\s+", called)[0])
        fits = 2 if norm_title(called) == name else 1 if head == name or norm_title(called).startswith(name + " ") and re.match(re.escape(title) + r"\s*[:.\u00b7\u2013-]", called, re.I) else 0
        if fits and x.get("primaryGenreName") == "Games":
            best = max(best or (0, 0, None), (fits, x.get("userRatingCount") or 0, x["trackId"]), key=lambda b: b[:2])
            if best[2] == x["trackId"]:
                maker = x.get("sellerName") or ""
    return {"ios": str(best[2]), **({"blog": name.replace(" ", "")} if maker.startswith("Supercell") else {})} if best else None


def source(title, ids):
    """Where to read, or None: many games write nowhere."""
    app = str((ids or {}).get("steam") or "")
    return {"steam": app} if app.isdigit() else _phone(title)


# ------------------------------------------------------------------ reading it

def _iso(stamp):
    return datetime.fromisoformat(stamp.replace("Z", "+00:00")).astimezone(timezone.utc).isoformat(timespec="seconds")


def _steam(app):
    rows = W._get(f"https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid={app}&count=12&maxlength=0&feeds=steam_community_announcements", timeout=15)["appnews"].get("newsitems") or []
    out = []
    for r in rows:
        text = r.get("contents") or ""
        pic = re.search(r"\{STEAM_CLAN(?:_LOC)?_IMAGE\}(/\d+/[0-9a-f]+\.(?:jpg|png))", text)
        plain = html.unescape(re.sub(r"\{STEAM_CLAN(?:_LOC)?_IMAGE\}\S*|https?://\S+|\[[^\]]{1,200}\]|\\", " ", text))
        out.append({"id": f"steam-{r['gid']}", "title": r["title"].strip(), "text": W._short(re.sub(r"\s+([,.;:!?])", r"\1", plain), 180), "at": datetime.fromtimestamp(r["date"], timezone.utc).isoformat(timespec="seconds"),
                    "url": f"https://store.steampowered.com/news/app/{app}", "pic": CLAN + pic[1] if pic else None, "what": "update" if "patchnotes" in (r.get("tags") or []) else "news"})
        if re.match(r"https://(?:steamstore-a\.akamaihd\.net|store\.steampowered\.com|steamcommunity\.com)/", r.get("url") or ""):
            out[-1]["url"] = r["url"]
    return out


def _app(n):
    x = (W._get(STORE + f"lookup?id={n}&country=us", timeout=12).get("results") or [None])[0]
    if not x or not x.get("currentVersionReleaseDate"):
        return []
    lines = [s.strip(" \u00b7\u2022*-\t") for s in (x.get("releaseNotes") or "").splitlines() if s.strip()]
    shot = next(iter([*(x.get("ipadScreenshotUrls") or []), *(x.get("screenshotUrls") or [])]), None)
    return [{"id": f"ios-{n}-{x.get('version')}", "title": f"Version {x.get('version')}", "text": W._short(" ".join(s if s[-1:] in ".!?:" else s + "." for s in lines), 220), "at": _iso(x["currentVersionReleaseDate"]),
             "url": re.sub(r"\?.*", "", x.get("trackViewUrl") or ""), "pic": shot, "icon": x.get("artworkUrl512"), "what": "update"}]


def _blog(name):
    from connectors import http
    page = http(f"https://supercell.com/en/games/{name}/blog/", timeout=15, retries=0)
    page = page if isinstance(page, str) else page.decode("utf-8", "replace")
    got = re.search(r'<script id="__NEXT_DATA__"[^>]*>(.*?)</script>', page, re.S)
    out = []
    for a in (json.loads(got[1])["props"]["pageProps"].get("articles") or []) if got else []:
        link, pic = a.get("linkUrl") or "", (a.get("thumbnail") or {}).get("imgUrl")
        if a.get("title") and a.get("publishDate") and re.fullmatch(r"/[\w/.%-]+", link):
            words = f"{link} {a['title']}".lower()
            out.append({"id": f"sc-{a['id']}", "title": html.unescape(a["title"]).strip(), "text": W._short(a.get("descriptionForNewsArchive") or "", 180), "at": _iso(a["publishDate"]), "url": "https://supercell.com" + link,
                        "pic": pic if (pic or "").startswith("https://") else None, "what": "update" if re.search(r"release-notes|balance|update|patch|season", words) else "news"})
    return out


def read(src):
    """Everything a game has said lately, newest first. One place being away leaves the others."""
    out, bad = [], None
    for k, get in (("steam", _steam), ("blog", _blog), ("ios", _app)):
        if src.get(k):
            try:
                out += get(src[k])
            except (RuntimeError, ValueError, KeyError, TypeError, OSError) as e:
                bad = e
    if bad and not out:
        raise RuntimeError(str(bad)[:120])
    if src.get("blog") and any(n["id"].startswith("sc-") for n in out):         # the version says the same as the news of that day, with less
        days = [datetime.fromisoformat(n["at"]) for n in out if n["id"].startswith("sc-")]
        out = [n for n in out if not n["id"].startswith("ios-") or all(abs(datetime.fromisoformat(n["at"]) - d) > timedelta(days=2) for d in days)]
    return sorted((({k: v for k, v in n.items() if v}) for n in out), key=lambda n: n["at"], reverse=True)[:12]


# ------------------------------------------------------------------ what is kept

def _kept():
    d = load_json(FILE, {}) or {}
    return d if isinstance(d, dict) else {}


def news(title, ids, patience=EVERY):
    """(where it writes, what it wrote) for one game, from disk when that is not old."""
    name = norm_title(title)
    old = _kept().get(name) or {}
    if old and time.time() - old.get("at", 0) < (patience if old.get("src") else 7 * 24 * 3600):        # a game that writes nowhere is asked about once a week
        return old.get("src"), old.get("v") or []
    try:
        src = old.get("src") or source(title, ids)
        got = {"src": src, "v": read(src) if src else [], "at": time.time()}
    except (RuntimeError, ValueError, KeyError, TypeError, OSError):
        if not old:
            raise RuntimeError("no answer")
        got = {**old, "at": time.time() - patience + 900}           # what was read stays, and is asked for again in a quarter of an hour
    with LOCK:
        d = _kept()
        d[name] = got
        mine = followed()
        for k in sorted((k for k in d if k not in mine), key=lambda k: d[k].get("at", 0))[:-60]:
            del d[k]
        save_json(FILE, d)
    return got["src"], got["v"]


def followed(mine=None):
    f = ((mine or me.load()).get("prefs") or {}).get("follow")
    return {k: v for k, v in f.items() if isinstance(v, dict) and v.get("title")} if isinstance(f, dict) else {}


def follow(title, ids, on, poster=None):
    name = norm_title(title)
    with me.LOCK:
        mine = me.load()
        f = followed(mine)
        if on and name not in f and len(f) >= MOST:
            return {"error": f"You follow {MOST} games already. Stop following one first."}
        if on:
            f[name] = {k: v for k, v in {"title": title, "ids": {"steam": ids["steam"]} if (ids or {}).get("steam") else {}, "since": now_iso(), "poster": poster}.items() if v or k == "ids"}
        else:
            f.pop(name, None)
        mine["prefs"]["follow"] = f
        save_json(me.FILE, mine)
    return {"ok": True}


def latest(days=45):
    """The news of all the games you follow, newest first, for the shelves and the notifications. Only from disk."""
    kept, out, since = _kept(), [], (datetime.now(timezone.utc) - timedelta(days=days)).isoformat()
    for name, f in followed().items():
        out += [{**n, "game": f["title"], "cover": f.get("poster"), "since": f.get("since") or ""} for n in (kept.get(name) or {}).get("v") or [] if n["at"] > since]
    return sorted(out, key=lambda n: n["at"], reverse=True)


def refresh():
    """Asks about the games you follow whose news is not fresh, one after the other."""
    if not TURN.acquire(blocking=False):
        return
    try:
        for f in followed().values():
            try:
                news(f["title"], f.get("ids"))
            except RuntimeError:
                pass
    finally:
        TURN.release()


def stamp():
    return "|".join(n["id"] for n in latest(14)[:12])


def keep():
    """While the app is open."""
    time.sleep(8)
    while True:
        try:
            refresh()
        except Exception as e:                      # one odd answer does not end this
            W.STATE["errors"]["news"] = str(e)[:80]
        time.sleep(300)


def day(iso, now=None):
    d, now = datetime.fromisoformat(iso).astimezone(), (now or datetime.now()).astimezone()
    n = (now.date() - d.date()).days
    return "Today" if n <= 0 else "Yesterday" if n == 1 else f"{d:%A}" if n < 7 else f"{d.day} {d:%B}" + (f" {d.year}" if d.year != now.year else "")


def tile(n, own=False):
    """`own`: on the page of the game itself, where its name says nothing new."""
    return {k: v for k, v in {"key": "news-" + n["id"], "kind": "game", "title": n["title"], "sub": day(n["at"]) if own else f"{n['game']}, {day(n['at'])[0].lower() + day(n['at'])[1:] if day(n['at']) in ('Today', 'Yesterday') else day(n['at'])}",
                              "wide": n.get("pic") or n.get("icon"), "poster": n.get("cover") or n.get("icon"), "link": n["url"]}.items() if v}
