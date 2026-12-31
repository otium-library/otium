"""Your sites, all on one page: a card for each, one button on it, and one button that brings everything up to date.

accounts.py knows how a site is connected and how one title gets there; outbox.py knows what a site lacks. This puts both together, and
takes everything a site lacks there in one go. That only ever happens because you pressed the button for it, or switched "keep in step" on.
"""
from __future__ import annotations

import threading
import time

import accounts
import outbox
from core import LIBRARY, load_config, shared

GOING: dict = {}                      # site -> {"done", "all", "bad", "stop"}: what is being taken there now
PAUSE = {"simkl": 1.1, "anilist": 2.1, "mal": 0.8}        # seconds between two titles: AniList allows thirty a minute, the others ask for patience too
ENDED: dict = {}                      # site -> what to say about the last time


def _library():
    return shared(LIBRARY, {}) or {"items": [], "sources": []}


def _many(n, one, more=None):
    return f"{n:,} {one if n == 1 else more or one + 's'}"


def page(q=None):
    lib, out, titles, keep = _library(), [], 0, bool(load_config().get("keep"))
    parcels = outbox.page({}, lib)
    for a in accounts.overview():
        s = a["key"]
        go, lack = GOING.get(s), []
        c = {**a, "short": a["group"] if a["state"] == "todo" else a["line"].split(", updated")[0], "todo": 0}
        if go:
            c.update(state="busy", short=f"Sending {go['done'] + 1} of {go['all']}" if go["done"] < go["all"] else "Almost done", part=go["done"] / max(1, go["all"]), act="stop", do="Stop")
        elif a["state"] == "busy":
            c["short"] = a["line"]
        elif a["state"] == "bad":
            c["short"] = "Needs a look"
        elif a.get("signIn") and (s == "simkl" or keep):       # its list is here, but nothing can go there
            c.update(short="Not signed in", act="signin", do="Sign in")
        elif s in accounts.SENDERS and a["state"] == "ok":
            lack = [it for it, _ in outbox.lacking(lib, s)]
            if lack:
                c.update(todo=len(lack), short=f"{_many(len(lack), 'title')} not there yet", act="send", do=f"Sync {len(lack):,}")
            elif s in ENDED:
                c["short"] = ENDED[s]
        elif s == "letterboxd" and parcels["files"]:
            made = next((f for f in parcels["files"] if f["made"]), None)
            f = made or parcels["files"][0]
            what = "for your watchlist" if f["kind"] == "watch" else "not there yet"
            c.update(todo=0 if made else f["count"], kind=f["kind"], url=f["url"], path=f["path"], act="taken" if made else "bring", do="Done" if made else "Add them",
                     short=f"Imported the {_many(f['inside'], 'film')}?" if made else f"{_many(f['count'], 'film')} {what}")
        elif s == "imdb" and (n := parcels["rate"] + parcels["watch"]):
            c.update(todo=n, act="walk", do="Add them", short=f"{_many(n, 'title')} not there yet")
        c["names"] = [it["title"] for it in lack[:4]]
        titles += c["todo"]
        out.append(c)
    return {"sites": out, "todo": titles, "keep": keep, "senders": [a["name"] for a in out if a.get("canSend")]}


def send(site):
    """Everything this site lacks, one title after the other. What cannot be delivered waits, as always."""
    if site not in accounts.SENDERS or not accounts.signed_in(site) or site in accounts.off():
        raise ValueError("sign in to this site first")
    todo = [it for it, _ in outbox.lacking(_library(), site)]
    if site in GOING or not todo:
        return {"ok": True}
    ENDED.pop(site, None)
    now = GOING[site] = {"done": 0, "all": len(todo), "bad": 0, "stop": False}

    def go():
        try:
            for n, it in enumerate(todo):
                if now["stop"]:
                    break
                if n:
                    time.sleep(PAUSE.get(site, 1))
                there = accounts._send(it["id"], site, it)
                now["bad"] += (accounts.notes(it["id"]).get(site) or {}).get("state") != "sent"
                now["done"] += 1
                if not there:                         # it cannot be reached: the rest would only fail as well
                    ENDED[site] = "Could not be reached. Try again later"
                    return
            good = now["done"] - now["bad"]
            ENDED[site] = (f"{_many(good, 'title')} sent" if good or not now["bad"] else "") + (f"{', ' if good else ''}{_many(now['bad'], 'title')} not taken" if now["bad"] else "")
        finally:
            GOING.pop(site, None)
    threading.Thread(target=go, daemon=True).start()
    return {"ok": True}


def act(b, read):
    """`read(then=...)` starts reading all lists anew, and does something when they are there."""
    op, site = b.get("op"), b.get("service")
    if op == "send":
        return send(site)
    if op == "stop":
        if site in GOING:
            GOING[site]["stop"] = True
        return {"ok": True}
    if op == "keep":
        return accounts.keep(bool(b.get("on")))
    if op == "sync":                                  # first the lists are read; what is missing then goes to the sites you keep in step, and to those you just said yes to
        yes = set(b.get("keys") or [])
        read(then=lambda: [send(s) for s in accounts.SENDERS if accounts.signed_in(s) and s not in accounts.off() and (accounts.sends(s) or s in yes)])
        return {"ok": True}
    raise ValueError("unknown")
