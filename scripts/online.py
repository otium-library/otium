"""Your profile online: what you choose to show of your library, at an address you can send to a friend.

Off until the person signs in, picks an address and switches it on. Only a picture of the chosen parts leaves the PC (`gather`), never the library:
no notes, no email address, no names of accounts, nothing hidden. The other side is `service/people.js`; what is chosen is kept there, so that every PC
of the person says the same. Signing in asks Google for the number of the account and nothing else.
"""
import base64
import hashlib
import json
import re
import secrets
import threading
import time
import urllib.error
import urllib.parse
import urllib.request

import accounts
import cloud
import connectors as C
import feats
import lookup
import me
import prefs
import shelves as S
import world as W
from core import DATA, LIBRARY, load_config, load_json, load_side, save_json

TOKEN = C.SECRETS / "people-token.json"
FILE = DATA / "online.json"             # what the service said last, and a mark of what it was sent. Nothing is lost with it.
KINDS = [("movie", "Films"), ("tv", "Series"), ("anime", "Anime"), ("game", "Games"), ("book", "Books"), ("manga", "Manga"), ("music", "Songs")]
PLACES = [("numbers", "The numbers", "Films, series, episodes, hours in games, achievements"), ("loved", "Favourites", "What you put first, rated 9.5 or higher, or marked as a favourite, with your rating"), ("lists", "Everything you have", "A shelf for each kind, and all of it behind \u201cSee all\u201d"), ("played", "Most played games", "With your hours"),
          ("rarest", "Rarest achievements", "And how few players have them"), ("feats", "Achievements by game", "How far you are in each, from Steam"), ("rates", "How you rate", "Your average, and how often you give each number"),
          ("genres", "What you watch most", "The genres of what you finished"), ("rated", "Your ratings", "What you gave, on every cover, and your best rated of each kind"), ("lately", "What you finished lately", "With the day"),
          ("plan", "Your plan", "What you want to get to"), ("langs", "Languages", "From Duolingo")]
TOP = [("banner", "Banner", "The wide picture of your profile here"), ("face", "Your picture", "The one of your profile here. Without it: the first letter of your name")]
PARTS = PLACES + TOP
USUAL = {**{k: k != "plan" for k, *_ in PLACES}, "banner": True, "face": True}
MOST, PARCEL = 3000, 900_000            # titles in a whole list, and letters sent at once
MODES = ("off", "link", "all")
NOT_SHOWN = {"hentai", "erotica", "erotic", "adult", "nsfw", "sexual content", "softcore"}       # neither on a public page nor anywhere else we send
LOCK = threading.RLock()
NOW = {"mark": None, "trying": None, "busy": False, "problem": "", "again": False, "later": 0, "check": False, "wait": 0}
PAUSE, PATIENCE = 15, 540          # seconds. The service takes a note from Google for ten minutes


class Out(RuntimeError):
    """The service no longer knows this PC: the person has to sign in again."""


def offered():
    return bool(accounts.DOOR and cloud.app_id())


def signed_in():
    return bool((load_json(TOKEN, {}) or {}).get("token"))


def _ask(method, what, body=None, token=None, missing=None, wait=25):
    head = {"User-Agent": C.UA, "Content-Type": "application/json", **({"Authorization": f"Bearer {token}"} if token else {})}
    req = urllib.request.Request(f"{accounts.DOOR}/api/people/{what}", data=None if body is None else json.dumps(body).encode(), headers=head, method=method)
    try:
        with cloud.OPEN.open(req, timeout=wait) as r:         # never follows to another address: the key goes along
            return json.loads(r.read(2_000_000))
    except urllib.error.HTTPError as e:
        with e:
            try:
                why = json.loads(e.read(10_000)).get("error") or ""
            except (ValueError, AttributeError):
                why = ""
        if e.code == 401 and token:
            raise Out("Sign in again.") from None
        if e.code == 404 and missing:
            raise missing from None
        if e.code >= 500:
            raise accounts.Away("Otium's service has a problem just now. Try again later.") from None
        raise RuntimeError(why or "Otium's service did not accept that.") from None
    except (OSError, ValueError):
        raise accounts.away() from None


# ------------------------------------------------------------------ signing in

def _code(text):
    return base64.urlsafe_b64encode(hashlib.sha256(text.encode()).digest()).rstrip(b"=").decode()


def begin(port):
    if not offered():
        raise ValueError("profiles are not available yet")
    accounts.reach()
    NOW.update(trying=None, problem="")
    mark = NOW["mark"] = {"at": time.time(), "state": secrets.token_urlsafe(24), "verifier": secrets.token_urlsafe(64)[:96], "nonce": secrets.token_urlsafe(32), "back": f"http://127.0.0.1:{port}/signin/google"}
    mark["url"] = cloud.GOOGLE["door"] + "?" + urllib.parse.urlencode({
        "client_id": cloud.app_id(), "redirect_uri": mark["back"], "response_type": "code", "scope": "openid", "state": mark["state"], "nonce": _code(mark["nonce"]),
        "code_challenge": _code(mark["verifier"]), "code_challenge_method": "S256", "prompt": "select_account"})
    return {"ok": True, "url": mark["url"]}


def mine(q):
    """Google sends everybody back to the same address. Whether this one belongs to a sign-in that began here."""
    return bool(NOW["mark"]) and secrets.compare_digest(str(q.get("state") or "").encode(), NOW["mark"]["state"].encode())


def end(q):
    mark = NOW["mark"]
    if not mine(q) or time.time() - mark["at"] > accounts.WAIT:
        raise ValueError("this sign-in was not started from the app")
    NOW["mark"] = None
    if not q.get("code"):
        raise ValueError("Google gave no permission")
    t = cloud._token({"grant_type": "authorization_code", "code": q["code"], "code_verifier": mark["verifier"], "redirect_uri": mark["back"]})
    note = {"id_token": t.get("id_token"), "nonce": mark["nonce"]}
    NOW["trying"] = mark
    try:
        _come_in(note, mark)
    except accounts.Away:
        threading.Thread(target=_try_on, args=(note, mark), daemon=True).start()
        return {"ok": True, "say": "Google said yes, but Otium's service cannot be reached just now. Otium keeps trying for a few minutes by itself. You can close this tab."}
    except BaseException:
        NOW["trying"] = None
        raise
    return {"ok": True}


def _come_in(note, mark):
    got = _ask("POST", "signin", note)
    if NOW["trying"] is mark:                       # not when you began again or gave up in the meantime
        save_json(TOKEN, {"token": got["token"]})
        save_json(FILE, {"me": got["me"]})
        NOW.update(trying=None, problem="", again=True)


def _try_on(note, mark):
    """The sign-in was fine and only the service was away: it is brought there as soon as it answers, so that nobody has to do it twice."""
    until, why = time.time() + PATIENCE, "Otium's service could not be reached. Sign in once more later, or on another network."
    while time.time() < until:
        time.sleep(PAUSE)
        if NOW["trying"] is not mark:
            return
        try:
            return _come_in(note, mark)
        except accounts.Away:
            continue
        except (RuntimeError, OSError, ValueError, KeyError, TypeError) as e:
            why = str(e)
            break
    if NOW["trying"] is mark:
        NOW.update(trying=None, problem=why)


# ------------------------------------------------------------------ what is shown

def apart(mine_=None, what="apart"):
    """Titles the person keeps off the page, by their id, with the name to show. "front": the ones they put first, in that order."""
    f = ((mine_ or me.load()).get("prefs") or {}).get(what)
    return {k: v for k, v in f.items() if isinstance(v, str)} if isinstance(f, dict) else {}


def _keep_off(ref, on, what="apart"):
    with me.LOCK:
        mine_ = me.load()
        f, other = apart(mine_, what), "front" if what == "apart" else "apart"
        it = next((i for i in (load_json(LIBRARY, {}) or {"items": []})["items"] if i["id"] == ref), None)
        if on and it:
            f = {ref: it["title"], **{k: v for k, v in f.items() if k != ref}}         # the last one put first is the first
            if ref in (there := apart(mine_, other)):
                mine_["prefs"][other] = {k: v for k, v in there.items() if k != ref}
        elif not on:
            f.pop(ref, None)
        else:
            raise ValueError("that title is not in your library")
        mine_["prefs"][what] = f
        save_json(me.FILE, mine_)
    NOW["again"] = True


def _fit(it):
    return not it.get("hidden") and it["medium"] != "learning" and not NOT_SHOWN & {str(g).lower() for g in (it.get("genres") or []) + ((it.get("extra") or {}).get("labels") or [])}


def ref(it):
    """What a title is called on the page, so that what is known of it can be opened. It says the kind and nothing else."""
    return f"{it['medium']}-{_code(it['id'])[:10]}" if it["medium"] in RATED else ""


def _tile(it, sub="", day="", score=False):
    t = S.from_item(it)
    return {k: v for k, v in {"ref": ref(it), "score": it.get("rating") if score else None, "title": it["title"], "sub": sub, "kind": it["medium"], "key": lookup.key_for(it) or "", "year": it.get("year"), "poster": t.get("poster"), "back": t.get("back"), "url": it.get("url"), "day": day}.items() if v}


def _trophies(items, ask):
    """Your Steam games with what you have in them. `ask`: Steam may be asked for the ones you played most; otherwise only what this PC knows."""
    out, most = [], sorted((i for i in items if feats.app_of(i)), key=lambda i: -S._hours(i))[:60]
    for n, it in enumerate(most):
        d = feats.page({"id": it["id"], "quick": not (ask and n < 24)}, {"items": [it]})
        if d.get("none") or d.get("unsure") or not d.get("done") or not d.get("total") or "private" in d.get("note", ""):       # what is private on Steam stays private here
            continue
        rare = sorted((f for f in d["feats"] if f["done"] and 0 < f["share"] < 50), key=lambda f: f["share"])[:12]
        best = [{"title": f["title"], "share": f["share"], **({"icon": f["icon"]} if (f.get("icon") or "").startswith("https:") else {})} for f in rare]
        every = [{k: v for k, v in {"title": f["title"], "text": f.get("text"), "icon": f.get("icon"), "share": f["share"], "day": f.get("day")}.items() if v} for f in d["feats"] if f["done"]]
        out.append({**_tile(it), "done": d["done"], "total": d["total"], "hours": round(S._hours(it), 1), "all": every[:150 if sum(len(t["all"]) for t in out) < 5000 else 20], "best": best, **({"rare": rare[0]["title"], "share": rare[0]["share"]} if rare else {})})
    return sorted(out, key=lambda t: (-(t["done"] == t["total"] >= 5), -t["done"]))


RATED = ("movie", "tv", "anime", "game", "book", "manga")


def _on(shown, k):
    """A page from before the banner could be chosen has a scene, as it always had. A picture of the person's own waits until they say so."""
    return bool(shown[k]) if k in shown else k == "banner" and prefs.who()["banner"] == "auto"


def _finished(it):
    day = ((it.get("dates") or {}).get("finished") or "")[:10]
    return day if it["status"] == "completed" and re.fullmatch(r"\d{4}-\d\d-\d\d", day) else ""


def _entry(it, shown):
    """A title in a whole list. Its rating, hours and day are only in it when the part they belong to is on the page."""
    p, t = it.get("progress") or {}, _tile(it, day=_finished(it) if shown.get("lately") else "", score=bool(shown.get("rated")))
    if it["medium"] == "music":
        t.pop("back", None)
    return {**t, **{k: v for k, v in {"state": it["status"] if it["status"] not in ("unknown", "saved") else "", "hours": round(S._hours(it), 1) if shown.get("played") and it["medium"] == "game" else 0, "by": it.get("creator") if it["medium"] in ("music", "book", "manga") else "",
                                      "genres": W.canon(it.get("genres"))[:4], "seen": p.get("done") if p.get("unit") in ("episodes", "chapters") else 0, "of": p.get("total") if p.get("unit") in ("episodes", "chapters") else 0}.items() if v}}


def _order(shown):
    """The parts in the order of the person. One that is newer than their choice stands where it usually does, after the part before it."""
    usual = [p[0] for p in PLACES]
    own = [k for k in shown.get("order") or [] if k in usual]
    for n, k in enumerate(usual):
        if k not in own:
            own.insert(next((own.index(b) + 1 for b in reversed(usual[:n]) if b in own), 0), k)
    return own


def gather(shown, ask=False):
    lib, mine_ = load_json(LIBRARY, {}) or {"items": []}, me.load()
    off = apart(mine_)
    items = [i for i in lib["items"] if i["id"] not in off and _fit(i)]
    known = feats.private([i for i in items if i["medium"] == "game"])
    NOW["check"] = None in known.values()                                                   # a game Steam has not been asked about waits for the answer
    items = [i for i in items if known.get(i["id"], False) is False]
    by, done = {i["id"]: i for i in items}, [i for i in items if i["status"] == "completed"]
    loved = sorted((i for i in items if i["medium"] != "music" and (i.get("favorite") or (i.get("rating") or 0) >= 9.5)), key=lambda i: (i.get("rating") or 0, S.last(i)), reverse=True)
    first = [by[k] for k in apart(mine_, "front") if k in by and by[k]["medium"] != "music"]
    loved = first + [i for i in loved if i not in first]
    out = {"accent": prefs.look().get("accent"), "back": S.scene(loved or sorted(done, key=S.last, reverse=True)) if _on(shown, "banner") and prefs.who()["banner"] == "auto" else ""}
    whole = {}
    trophies = _trophies(items, ask) if any(shown.get(k) for k in ("feats", "numbers", "rarest")) else []
    scored, given = bool(shown.get("rated")), [i for i in items if i.get("rating") and i["medium"] in RATED]
    if shown.get("numbers"):
        n = lambda *kinds: len([i for i in done if i["medium"] in kinds])
        out["numbers"] = [{"label": a, "n": b} for a, b in (("Films watched", n("movie")), ("Series and anime finished", n("tv", "anime")), ("Episodes seen", sum((i.get("progress") or {}).get("done") or 0 for i in items if i["medium"] in ("tv", "anime") and (i.get("progress") or {}).get("unit") == "episodes")), ("Hours in games", round(sum(S._hours(i) for i in items if i["medium"] == "game"))),
                                                          ("Achievements", sum(t["done"] for t in trophies)), ("Books and manga read", n("book", "manga"))) if b]
    if shown.get("feats"):
        out["feats"] = [{k: v for k, v in {**t, "best": t["best"][:5]}.items() if k != "all" and (k != "hours" or shown.get("played"))} for t in trophies[:24]]
    if shown.get("rarest"):
        out["rarest"] = sorted(({**f, "game": t["title"], "ref": t["ref"]} for t in trophies for f in t["best"]), key=lambda f: f["share"])[:12]
    if shown.get("played"):
        whole["played"] = [{**_tile(i, score=scored), "hours": round(S._hours(i), 1)} for i in sorted((i for i in items if i["medium"] == "game" and S._hours(i) >= 1), key=lambda i: -S._hours(i))]
    if shown.get("rates") and given:
        hist = [0] * 10
        for i in given:
            hist[max(1, min(10, round(i["rating"]))) - 1] += 1
        out["rates"] = {"hist": hist, "average": round(sum(i["rating"] for i in given) / len(given), 1)}
    if shown.get("genres"):
        count = {}
        for i in done:
            if i["medium"] in ("movie", "tv", "anime"):
                for g in W.canon(i.get("genres")):
                    count[g] = count.get(g, 0) + 1
        out["genres"] = [{"label": g, "n": n} for g, n in sorted(count.items(), key=lambda x: (-x[1], x[0]))[:8]]
    if scored:
        best = sorted(given, key=lambda i: (i["rating"], S.last(i)), reverse=True)
        out["rated"] = {k: some for k in RATED if (some := [_tile(i, score=True) for i in best if i["medium"] == k][:24])}
    if shown.get("langs"):
        out["langs"] = [{"label": i["title"], "n": n} for i in sorted((i for i in lib["items"] if not i.get("hidden") and i["id"] not in off and i["medium"] == "learning" and i["ids"].get("duolingo")), key=lambda i: -((i.get("progress") or {}).get("done") or 0))[:8] if (n := (i.get("progress") or {}).get("done") or 0)]
    if shown.get("loved"):
        whole["loved"] = [_tile(i, score=True) for i in loved]
    if shown.get("lately"):
        seen, late = set(), []
        for e in mine_["diary"]:                                       # only what is still in the library: what was removed or hidden is not told
            if e["what"] == "finished" and e.get("ref") in by and e["ref"] not in seen:
                late.append((e["date"][:10], by[e["ref"]]))
                seen.add(e["ref"])
        late += [(((i.get("dates") or {}).get("finished") or "")[:10], i) for i in done if i["id"] not in seen and i["medium"] != "music" and re.match(r"\d{4}-\d\d-\d\d", (i.get("dates") or {}).get("finished") or "")]
        whole["lately"] = [_tile(i, "Finished", day, scored) for day, i in sorted(late, key=lambda x: x[0], reverse=True)]
    if shown.get("plan"):
        whole["plan"] = [_tile(i) for i in sorted((i for i in items if i["status"] == "planned" and i["medium"] != "music"), key=lambda i: (i.get("dates") or {}).get("added") or S.last(i), reverse=True)]
    for k, some in whole.items():
        out[k] = some[:24]
    whole = {k: some for k, some in whole.items() if len(some) > 24}                         # otherwise all of it is on the page
    if shown.get("feats"):
        whole["feats"] = [{k: v for k, v in t.items() if k != "best" and (k != "hours" or shown.get("played"))} for t in trophies]
    if shown.get("lists"):
        for k, _ in KINDS:
            if shown.get(k, True):
                some = [_entry(i, shown) for i in sorted((i for i in items if i["medium"] == k and (i["status"] != "planned" or shown.get("plan"))), key=S.last, reverse=True)]
                whole[k] = list({(t["title"].lower(), t.get("by", "").lower()): t for t in reversed(some)}.values())[::-1] if k == "music" else some      # one song is often kept in several versions
    return {**out, "lists": {k: some[:MOST] for k, some in whole.items() if some}}


def bare(data):
    """A JPEG without the notes a camera writes into it: where it was taken, when, and with what."""
    if data[:2] != b"\xff\xd8":
        return data
    out, at = [data[:2]], 2
    while at + 4 <= len(data) and data[at] == 0xFF and data[at + 1] != 0xDA:
        size = 2 + int.from_bytes(data[at + 2:at + 4], "big")
        if not (0xE1 <= data[at + 1] <= 0xEF or data[at + 1] == 0xFE):
            out.append(data[at:at + size])
        at += size
    return b"".join(out) + data[at:]


def _face(what="pic", most=200_000):
    name = prefs.who()[what]
    data = bare((prefs.PICTURES / name).read_bytes()) if name and name not in ("auto", "off") else b""
    return base64.b64encode(data).decode() if len(data) <= most else ""


# ------------------------------------------------------------------ keeping it up to date

def _token():
    t = (load_json(TOKEN, {}) or {}).get("token")
    if not t:
        raise Out("Sign in first.")
    return t


def _keep(got, **more):
    save_json(FILE, {**(load_side(FILE, {}) or {}), "me": got, **more})
    return got


def send(change=None, ask=False):
    """Brings the page to what the library says now. `change` is what the person has just chosen; it always goes, the rest only when it is different."""
    with LOCK:
        token, change = _token(), change or {}
        now = _keep(_ask("GET", "me", token=token))                    # another PC of yours may have chosen something else since
        if now["down"]:
            return now
        mode, shown = change.get("mode", now["mode"]), change.get("parts") or now["parts"] or USUAL
        body = dict(change)
        if mode != "off":
            own = prefs.who()
            data = gather(shown, ask)
            lists = data.pop("lists")
            page = {"name": own["name"], "about": own["bio"], "data": data, "face": _face() if shown.get("face") else ""}
            wide = _face("banner", 1_250_000) if shown.get("banner") else ""
            hung = base64.urlsafe_b64encode(hashlib.sha256(wide.encode()).digest()).decode()[:12] if wide else ""
            mark = hashlib.sha256(json.dumps([page, hung], sort_keys=True).encode()).hexdigest()
            if change or mark != (load_side(FILE, {}) or {}).get("sent"):
                body.update(page, parts=shown)
                if hung != now.get("wide", ""):                     # it is large, so it only goes when it is another one
                    body["wide"] = wide
            if not body and marks_same(lists, now):
                return now
        elif not body:
            return now
        got = _ask("POST", "me", body, token) if body else now
        if mode != "off":
            got = _send_lists(lists, got, token)
        return _keep(got, sent=mark if mode != "off" else "", when=time.time())


def marks_same(lists, now):
    return (now.get("lists") or {}) == {k: _code(json.dumps(some, sort_keys=True))[:12] for k, some in lists.items()}


def _send_lists(lists, got, token):
    """The whole lists, only the ones that are different there, and several in one go as long as they are small."""
    marks = {k: _code(json.dumps(some, sort_keys=True))[:12] for k, some in lists.items()}
    there, parcel, size = got.get("lists") or {}, {}, 0
    for k in [k for k in lists if marks[k] != there.get(k)] + [k for k in there if k not in lists]:
        some = lists.get(k) or []
        n = len(json.dumps(some))
        if parcel and size + n > PARCEL:
            got, parcel, size = _ask("POST", "me", {"lists": parcel}, token), {}, 0
        parcel[k], size = {"stamp": marks.get(k, ""), "tiles": some}, size + n
    return _ask("POST", "me", {"lists": parcel}, token) if parcel else got


def _quietly(**k):
    NOW.update(busy=True, later=0)
    try:
        send(**k)
        NOW["problem"] = ""
    except Out:
        TOKEN.unlink(missing_ok=True)
        NOW["problem"] = "You were signed out. Sign in again."
    except accounts.Away as e:
        NOW.update(problem=str(e), later=time.time() + 600)
    except (RuntimeError, OSError, ValueError) as e:
        NOW["problem"] = str(e)
    finally:
        NOW["busy"] = False


def _top():
    return prefs.who(), prefs.look().get("accent")


def keep_up(leaving):
    """At once when your name, picture, banner or colour changed, a few minutes after something else did, and every six hours, when Steam is asked for new achievements as well."""
    seen, full, top = None, 0.0, _top()
    while not leaving.wait(20):
        if not signed_in() or not offered():
            continue
        marks = tuple(f.stat().st_mtime if f.exists() else 0 for f in (LIBRARY, me.FILE))
        big = time.time() - full > 6 * 3600
        if (now := _top()) != top:
            top, NOW["again"] = now, True
        if NOW["check"] and time.time() > NOW["wait"]:
            fine = feats.ask_private([i for i in (load_json(LIBRARY, {}) or {"items": []})["items"] if i["medium"] == "game" and _fit(i)])
            NOW.update(again=True, check=False, wait=0 if fine else time.time() + 900)
        if NOW["again"] or 0 < NOW["later"] < time.time() or big or (marks != seen and all(time.time() - m > 90 for m in marks)):
            NOW["again"], seen = False, marks
            if big:
                full = time.time()
            if ((load_side(FILE, {}) or {}).get("me") or {}).get("mode", "off") != "off" or big:
                _quietly(ask=big)


def suggest(name):
    """An address made of the name, as a beginning."""
    import unicodedata
    s = re.sub(r"[^a-z0-9]+", "-", unicodedata.normalize("NFKD", name or "").encode("ascii", "ignore").decode().lower()).strip("-")[:24].strip("-")
    return s if len(s) >= 3 else ""


def _kinds(shown):
    count = {}
    for i in (load_json(LIBRARY, {}) or {"items": []})["items"]:
        if _fit(i):
            count[i["medium"]] = count.get(i["medium"], 0) + 1
    return [{"key": k, "label": a, "n": count.get(k, 0), "on": bool(shown.get(k, True))} for k, a in KINDS]


def page(q=None):
    st = load_side(FILE, {}) or {}
    if NOW["mark"] and time.time() - NOW["mark"]["at"] > accounts.WAIT:
        NOW["mark"] = None
    on, own = signed_in(), st.get("me") or {}
    own = own if on else {}
    shown = own.get("parts") or USUAL
    return {"offered": offered(), "on": on, "waiting": NOW["mark"]["url"] if NOW["mark"] else "", "busy": NOW["busy"] or bool(NOW["trying"]), "problem": "Google said yes. Otium's service cannot be reached just now, so Otium keeps trying for a few minutes." if NOW["trying"] else NOW["problem"], "handle": own.get("handle") or "", "suggest": suggest(prefs.who()["name"]), "mode": own.get("mode") or "off",
            "link": own.get("link") or "", "down": bool(own.get("down")), "site": re.sub(r"^https?://", "", accounts.DOOR) + "/u/", "apart": [{"key": k, "label": t} for k, t in sorted(apart().items(), key=lambda x: x[1].lower())], "front": [{"key": k, "label": t} for k, t in apart(what="front").items()], "parts": [{"key": k, "label": a, "text": b, "on": _on(shown, k)} for k, a, b in sorted(PLACES, key=lambda p: _order(shown).index(p[0])) + TOP], "kinds": _kinds(shown) if on else [],
            "when": accounts._ago(time.strftime("%Y-%m-%dT%H:%M:%S+00:00", time.gmtime(st["when"]))) if on and st.get("when") else ""}


def act(b, port):
    op = b.get("op")
    if op == "signin":
        return begin(port)
    if op in ("apart", "front"):
        _keep_off(b.get("id"), bool(b.get("on")), op)
        return {"ok": True}
    if op == "cancel":
        NOW.update(mark=None, trying=None)
        return {"ok": True}
    if op == "out":
        try:
            _ask("POST", "out", {}, _token())
        except RuntimeError:
            pass                                    # signed out here in any case; the profile stays as it is
        TOKEN.unlink(missing_ok=True)
        FILE.unlink(missing_ok=True)
        NOW["problem"] = ""
        return {"ok": True}
    try:
        if op == "erase":
            _ask("DELETE", "me", token=_token())
            TOKEN.unlink(missing_ok=True)
            FILE.unlink(missing_ok=True)
        elif op == "set":
            change = {}
            if b.get("name") is not None:
                change["handle"] = str(b["name"]).strip().lower()
            if b.get("value") in MODES:
                change["mode"] = b["value"]
            if b.get("kinds") is not None:
                change["parts"] = {k: k in b["kinds"] for k, *_ in PARTS + KINDS}
                order = b.get("rows") or ((load_side(FILE, {}) or {}).get("me") or {}).get("parts", {}).get("order")
                if order:
                    change["parts"]["order"] = [k for k in order if any(k == p[0] for p in PLACES)]
            send(change)
        elif op == "fresh":
            send({"fresh": True})
        elif op == "now":
            send(ask=True)
        else:
            raise ValueError("unknown")
    except Out:
        TOKEN.unlink(missing_ok=True)
        NOW["problem"] = "You were signed out. Sign in again."
        raise ValueError("you were signed out. Sign in again") from None
    NOW["problem"] = ""
    return {"ok": True}
