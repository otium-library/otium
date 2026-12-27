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
from core import DATA, LIBRARY, load_config, load_json, load_side, save_json

TOKEN = C.SECRETS / "people-token.json"
FILE = DATA / "online.json"             # what the service said last, and a mark of what it was sent. Nothing is lost with it.
PARTS = [("numbers", "The numbers", "Films, series, hours in games, achievements"), ("feats", "Game achievements", "From your Steam games"), ("loved", "Favourites", "What you rated 9.5 or higher, or marked as a favourite"),
         ("lately", "What you finished lately", "With the day"), ("plan", "Your plan", "What you want to get to"), ("face", "Your picture", "The one of your profile here. Without it: the first letter of your name")]
USUAL = {"numbers": True, "feats": True, "loved": True, "lately": True, "plan": False, "face": True}
MODES = ("off", "link", "all")
NOT_SHOWN = {"hentai", "erotica", "erotic", "adult", "nsfw", "sexual content", "softcore"}       # neither on a public page nor anywhere else we send
LOCK = threading.RLock()
NOW = {"mark": None, "trying": None, "busy": False, "problem": "", "again": False, "later": 0}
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

def apart(mine_=None):
    """Titles the person keeps off the page, by their id, with the name to show."""
    f = ((mine_ or me.load()).get("prefs") or {}).get("apart")
    return {k: v for k, v in f.items() if isinstance(v, str)} if isinstance(f, dict) else {}


def _keep_off(ref, on):
    with me.LOCK:
        mine_ = me.load()
        f, it = apart(mine_), next((i for i in (load_json(LIBRARY, {}) or {"items": []})["items"] if i["id"] == ref), None)
        if on and it:
            f[ref] = it["title"]
        elif not on:
            f.pop(ref, None)
        else:
            raise ValueError("that title is not in your library")
        mine_["prefs"]["apart"] = f
        save_json(me.FILE, mine_)
    NOW["again"] = True


def _fit(it):
    return not it.get("hidden") and it["medium"] != "learning" and not NOT_SHOWN & {str(g).lower() for g in (it.get("genres") or []) + ((it.get("extra") or {}).get("labels") or [])}


def _tile(it, sub="", day=""):
    t = S.from_item(it)
    return {k: v for k, v in {"title": it["title"], "sub": sub, "kind": it["medium"], "key": lookup.key_for(it) or "", "year": it.get("year"), "poster": t.get("poster"), "back": t.get("back"), "url": it.get("url"), "day": day}.items() if v}


def _trophies(items, ask):
    """Your Steam games with what you have in them. `ask`: Steam may be asked for the ones you played most; otherwise only what this PC knows."""
    out, most = [], sorted((i for i in items if feats.app_of(i)), key=lambda i: -S._hours(i))[:60]
    for n, it in enumerate(most):
        d = feats.page({"id": it["id"], "quick": not (ask and n < 24)}, {"items": [it]})
        if d.get("none") or d.get("unsure") or not d.get("done") or not d.get("total") or "private" in d.get("note", ""):       # what is private on Steam stays private here
            continue
        rare = min((f for f in d["feats"] if f["done"] and f["share"] > 0), key=lambda f: f["share"], default=None)
        out.append({**_tile(it), "done": d["done"], "total": d["total"], **({"rare": rare["title"], "share": rare["share"]} if rare and rare["share"] < 50 else {})})
    return sorted(out, key=lambda t: (-(t["done"] == t["total"]), -t["done"] / t["total"], -t["done"]))


def gather(shown, ask=False):
    lib, mine_ = load_json(LIBRARY, {}) or {"items": []}, me.load()
    off = apart(mine_)
    items = [i for i in lib["items"] if i["id"] not in off and _fit(i)]
    by, done = {i["id"]: i for i in items}, [i for i in items if i["status"] == "completed"]
    loved = sorted((i for i in items if i["medium"] != "music" and (i.get("favorite") or (i.get("rating") or 0) >= 9.5)), key=lambda i: (i.get("rating") or 0, S.last(i)), reverse=True)
    wide = [b for i in loved or done if i["medium"] in ("movie", "tv", "anime", "game") and (b := (i.get("extra") or {}).get("backdrop"))]
    out = {"accent": prefs.look().get("accent"), "back": wide[0] if wide else ""}
    trophies = _trophies(items, ask) if shown.get("feats") or shown.get("numbers") else []
    if shown.get("numbers"):
        n = lambda *kinds: len([i for i in done if i["medium"] in kinds])
        out["numbers"] = [{"label": a, "n": b} for a, b in (("Films watched", n("movie")), ("Series and anime finished", n("tv", "anime")), ("Hours in games", round(sum(S._hours(i) for i in items if i["medium"] == "game"))),
                                                          ("Achievements", sum(t["done"] for t in trophies)), ("Books and manga read", n("book", "manga"))) if b]
    if shown.get("feats"):
        out["feats"] = trophies[:24]
    if shown.get("loved"):
        out["loved"] = [_tile(i, f"Gave it {i['rating']:g}" if i.get("rating") else "") for i in loved[:24]]
    if shown.get("lately"):
        seen, late = set(), []
        for e in mine_["diary"]:                                       # only what is still in the library: what was removed or hidden is not told
            if e["what"] == "finished" and e.get("ref") in by and e["ref"] not in seen:
                late.append((e["date"][:10], by[e["ref"]]))
                seen.add(e["ref"])
        late += [(((i.get("dates") or {}).get("finished") or "")[:10], i) for i in done if i["id"] not in seen and i["medium"] != "music" and re.match(r"\d{4}-\d\d-\d\d", (i.get("dates") or {}).get("finished") or "")]
        out["lately"] = [_tile(i, "Finished", day) for day, i in sorted(late, key=lambda x: x[0], reverse=True)[:24]]
    if shown.get("plan"):
        out["plan"] = [_tile(i) for i in sorted((i for i in items if i["status"] == "planned" and i["medium"] != "music"), key=lambda i: (i.get("dates") or {}).get("added") or S.last(i), reverse=True)[:24]]
    return out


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


def _face():
    name = prefs.who()["pic"]
    data = bare((prefs.PICTURES / name).read_bytes()) if name else b""
    return base64.b64encode(data).decode() if len(data) <= 200_000 else ""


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
            page = {"name": own["name"], "about": own["bio"], "data": gather(shown, ask), "face": _face() if shown.get("face") else ""}
            mark = hashlib.sha256(json.dumps(page, sort_keys=True).encode()).hexdigest()
            if change or mark != (load_side(FILE, {}) or {}).get("sent"):
                body.update(page, parts=shown)
        elif not body:
            return now
        if not body:
            return now
        got = _ask("POST", "me", body, token)
        return _keep(got, sent=mark if mode != "off" else "", when=time.time())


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


def keep_up(leaving):
    """A few minutes after something changed, and every six hours, when Steam is asked for new achievements as well."""
    seen, full = None, 0.0
    while not leaving.wait(20):
        if not signed_in() or not offered():
            continue
        marks = tuple(f.stat().st_mtime if f.exists() else 0 for f in (LIBRARY, me.FILE))
        big = time.time() - full > 6 * 3600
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


def page(q=None):
    st = load_side(FILE, {}) or {}
    if NOW["mark"] and time.time() - NOW["mark"]["at"] > accounts.WAIT:
        NOW["mark"] = None
    on, own = signed_in(), st.get("me") or {}
    own = own if on else {}
    shown = own.get("parts") or USUAL
    return {"offered": offered(), "on": on, "waiting": NOW["mark"]["url"] if NOW["mark"] else "", "busy": NOW["busy"] or bool(NOW["trying"]), "problem": "Google said yes. Otium's service cannot be reached just now, so Otium keeps trying for a few minutes." if NOW["trying"] else NOW["problem"], "handle": own.get("handle") or "", "suggest": suggest(prefs.who()["name"]), "mode": own.get("mode") or "off",
            "link": own.get("link") or "", "down": bool(own.get("down")), "site": re.sub(r"^https?://", "", accounts.DOOR) + "/u/", "apart": [{"key": k, "label": t} for k, t in sorted(apart().items(), key=lambda x: x[1].lower())], "parts": [{"key": k, "label": a, "text": b, "on": bool(shown.get(k))} for k, a, b in PARTS],
            "when": accounts._ago(time.strftime("%Y-%m-%dT%H:%M:%S+00:00", time.gmtime(st["when"]))) if on and st.get("when") else ""}


def act(b, port):
    op = b.get("op")
    if op == "signin":
        return begin(port)
    if op == "apart":
        _keep_off(b.get("id"), bool(b.get("on")))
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
                change["parts"] = {k: k in b["kinds"] for k, *_ in PARTS}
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
