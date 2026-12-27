"""The service behind the profiles: signing in, showing exactly what was chosen, and everything that must not work."""
import base64
import hashlib
import json
import re
import shutil
import subprocess
import sys
import unittest
import urllib.error
import urllib.parse
import urllib.request
from html.parser import HTMLParser
from pathlib import Path

HERE = Path(__file__).resolve().parent
SERVICE = HERE.parent / "service"
sys.path[:0] = [str(HERE.parent / "scripts")]
NODE = shutil.which("node")
NEW = bool(NODE) and subprocess.run([NODE, "--no-warnings", "-e", "require('node:sqlite')"], capture_output=True).returncode == 0
NONCE = "n" * 40
EVIL = "<img src=x onerror=alert(1)>\"'"
JPG = base64.b64encode(b"\xff\xd8\xff" + b"\x01" * 500).decode()
FILM = {"title": "Pulp Fiction", "sub": "You gave it 9.5", "kind": "movie", "key": "movie-pulp-fiction-1994", "year": 1994, "poster": "https://image.tmdb.org/t/p/w342/a.jpg", "url": "https://www.themoviedb.org/movie/680"}
DATA = {"accent": "#7FC8F8", "back": "https://image.tmdb.org/t/p/w1280/b.jpg", "numbers": [{"label": "Films watched", "n": 412}], "loved": [FILM], "lately": [{**FILM, "title": "Loki", "day": "2026-12-20"}],
        "feats": [{"title": "Cyberpunk 2077", "kind": "game", "done": 57, "total": 57, "rare": "The Star", "share": 9.7}], "plan": [{**FILM, "title": "Secret Plan"}]}
ALL = {"numbers": True, "feats": True, "loved": True, "lately": True, "plan": False, "face": True}


def start():
    run = subprocess.Popen([NODE, "--no-warnings", str(HERE / "people.mjs"), str(SERVICE)], stdout=subprocess.PIPE, text=True)
    return run, json.loads(run.stdout.readline())


def h_(text):
    return text.replace("&", "&amp;")


def stop(run):
    run.kill()
    run.wait()
    run.stdout.close()


@unittest.skipUnless(NEW, "needs a Node with a database in it (22.13 or newer)")
class People(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.run_, ports = start()
        cls.at, cls.google = (f"http://127.0.0.1:{ports[k]}" for k in ("at", "google"))
        cls.n = 0

    @classmethod
    def tearDownClass(cls):
        stop(cls.run_)

    def ask(self, method, path, body=None, token=None, form=None):
        data = json.dumps(body).encode() if body is not None else urllib.parse.urlencode(form).encode() if form is not None else None
        req = urllib.request.Request(self.at + path, data=data, method=method, headers={**({"Authorization": f"Bearer {token}"} if token else {}), "Content-Type": "application/json" if form is None else "application/x-www-form-urlencoded"})
        try:
            with urllib.request.urlopen(req, timeout=20) as r:
                self.head, raw, code = r.headers, r.read(), r.status
        except urllib.error.HTTPError as e:
            with e:
                self.head, raw, code = e.headers, e.read(), e.code
        return code, json.loads(raw) if "json" in (self.head.get("Content-Type") or "") else raw if "image" in self.head["Content-Type"] else raw.decode()

    def note(self, nonce=NONCE, wrong=False, alg="RS256", **more):
        d = {"sub": "1", "nonce": base64.urlsafe_b64encode(hashlib.sha256(nonce.encode()).digest()).rstrip(b"=").decode(), **more}
        with urllib.request.urlopen(urllib.request.Request(self.google + "/note", data=json.dumps({"note": d, "wrong": wrong, "alg": alg}).encode())) as r:
            return r.read().decode()

    def someone(self, handle=None, mode="link", data=DATA, parts=ALL, **more):
        type(self).n += 1
        sub = f"{type(self).n:08d}"
        code, d = self.ask("POST", "/api/people/signin", {"id_token": self.note(sub=sub), "nonce": NONCE})
        self.assertEqual((code, d["me"]["mode"], d["me"]["handle"]), (200, "off", ""))
        if handle:
            code, me = self.ask("POST", "/api/people/me", {"handle": handle, "mode": mode, "parts": parts, "data": data, "name": "Rafi", "about": "Slow films", "face": JPG, **more}, d["token"])
            self.assertEqual(code, 200, me)
            return d["token"], me, sub
        return d["token"], d["me"], sub

    def dump(self):
        return self.ask("GET", "/dump")[1]

    def test_only_a_real_and_fresh_note_opens_the_door(self):
        late = {"iat": 1, "exp": 2}
        for what, n in {"signed by somebody else": self.note(wrong=True), "for another app": self.note(aud="EVIL"), "from somebody else": self.note(iss="https://evil.example"), "an old one": self.note(**late), "not signed": self.note(alg="none"),
                        "asked for by another copy": self.note(nonce="m" * 40), "without a number": self.note(sub=""), "no note": "a.b.c", "nothing": None}.items():
            with self.subTest(what):
                self.assertEqual(self.ask("POST", "/api/people/signin", {"id_token": n, "nonce": NONCE})[0], 401)
        for token in (None, "x" * 43, "short"):
            self.assertEqual(self.ask("GET", "/api/people/me", token=token)[0], 401)

    def test_who_you_are_is_not_kept(self):
        token, _, sub = self.someone("quiet-one")
        kept = json.dumps(self.dump())
        self.assertNotIn(sub, kept)
        self.assertNotIn(token, kept)

    def test_the_same_person_comes_back_to_the_same_profile(self):
        _, me, sub = self.someone("comes-back")
        again = self.ask("POST", "/api/people/signin", {"id_token": self.note(sub=sub), "nonce": NONCE})[1]
        self.assertEqual((again["me"]["handle"], again["me"]["link"]), ("comes-back", me["link"]))

    def test_a_link_opens_it_and_nothing_else_does(self):
        _, me, _ = self.someone("by-link")
        self.assertRegex(me["link"], r"/u/by-link/[\w-]{22}$")
        path = urllib.parse.urlsplit(me["link"]).path
        code, page = self.ask("GET", path)
        self.assertEqual(code, 200)
        self.assertIn("Pulp Fiction", page)
        self.assertIn("noindex", self.head["X-Robots-Tag"])
        never = self.ask("GET", "/u/nobody-here")
        for p in ("/u/by-link", "/u/by-link/" + "a" * 22, "/api/people?what=page&handle=by-link"):
            self.assertEqual(self.ask("GET", p), never)                       # it cannot even be told that somebody has this address
        self.assertEqual(self.ask("GET", "/api/people/get?handle=by-link")[0], 404)
        self.assertEqual(self.ask("GET", "/api/people/find?q=by-l")[1], {"people": []})

    def test_a_new_link_closes_the_old_one(self):
        token, me, _ = self.someone("new-link")
        old = urllib.parse.urlsplit(me["link"]).path
        new = urllib.parse.urlsplit(self.ask("POST", "/api/people/me", {"fresh": True}, token)[1]["link"]).path
        self.assertEqual((old == new, self.ask("GET", old)[0], self.ask("GET", new)[0]), (False, 404, 200))

    def test_only_what_was_chosen_is_there(self):
        token, me, _ = self.someone("chosen", "all")
        page = self.ask("GET", "/u/chosen")[1]
        self.assertNotIn("Secret Plan", page)
        self.assertNotIn("Secret Plan", json.dumps(self.dump()))              # not hidden: it never got in
        self.ask("POST", "/api/people/me", {"parts": {**ALL, "loved": False}}, token)
        self.assertNotIn("Pulp Fiction", self.ask("GET", "/u/chosen")[1])
        self.assertNotIn("Pulp Fiction", json.dumps(next(p for p in self.dump()["people"] if p["handle"] == "chosen")))

    def test_off_means_that_nothing_is_there(self):
        token, _, _ = self.someone("switched-off", "all")
        self.assertEqual(self.ask("POST", "/api/people/me", {"mode": "off"}, token)[1]["link"], "")
        self.assertEqual(self.ask("GET", "/u/switched-off")[0], 404)
        p = next(p for p in self.dump()["people"] if p["handle"] == "switched-off")
        self.assertEqual((p["data"], p["name"], p["about"], p["face"]), ("{}", "", "", ""))
        self.ask("POST", "/api/people/me", {"data": DATA, "name": "Rafi"}, token)                      # a PC that has not heard of it yet
        self.assertEqual(next(p for p in self.dump()["people"] if p["handle"] == "switched-off")["data"], "{}")

    def test_deleting_takes_everything(self):
        token, _, sub = self.someone("deleted", "all")
        self.ask("POST", "/report", form={"handle": "deleted", "why": "other"})
        before = {k: len(v) for k, v in self.dump().items()}
        self.assertEqual(self.ask("DELETE", "/api/people/me", token=token)[0], 200)
        self.assertEqual({k: before[k] - len(v) for k, v in self.dump().items()}, {"people": 1, "doors": 1, "reports": 1, "banners": 0, "lists": 0})
        self.assertEqual(self.ask("GET", "/api/people/me", token=token)[0], 401)

    def test_an_address_belongs_to_one_person(self):
        self.someone("taken")
        token, _, _ = self.someone()
        self.assertEqual(self.ask("POST", "/api/people/me", {"handle": "TAKEN"}, token)[0], 409)
        for bad in ("ab", "a" * 25, "-abc", "abc-", "a--b", "o tium", "admin", "otium", "ünal", "a/b", "../x", None, 7):
            self.assertEqual(self.ask("POST", "/api/people/me", {"handle": bad}, token)[0], 400, bad)
        self.assertEqual(self.ask("POST", "/api/people/me", {"mode": "all"}, token)[0], 400)            # no address yet

    def test_everybody_can_be_found_by_name(self):
        self.someone("find-me", "all", name="Zoë 100%")
        for q in ("find", "zoë", "ZOË 100%"):
            self.assertEqual([p["handle"] for p in self.ask("GET", "/api/people/find?" + urllib.parse.urlencode({"q": q}))[1]["people"]], ["find-me"] if q != "ZOË 100%" else ["find-me"])
        for q in ("f", "%%", "__", ""):
            self.assertEqual(self.ask("GET", "/api/people/find?" + urllib.parse.urlencode({"q": q}))[1]["people"], [])

    def test_words_of_a_stranger_stay_words(self):
        evil = '"><script>alert(1)</script><img src=x onerror=alert(1)>'
        self.someone("evil", "all", name=evil, about=evil, data={"accent": '"/><script>', "back": 'https://image.tmdb.org/"onload="x', "loved": [{**FILM, "title": evil, "sub": evil, "poster": "https://evil.example/a.png", "url": "javascript:alert(1)", "kind": evil}],
                     "numbers": [{"label": evil, "n": "7"}, {"label": evil, "n": 7}], "feats": [{"title": evil, "done": 1, "total": 2, "rare": evil, "share": 1, "best": [{"title": evil, "share": 1, "icon": "https://evil.example/i.png"}]}], "secret": "kept?", "genres": [{"label": evil, "n": 3}], "langs": [{"label": evil, "n": 3}], "rates": {"hist": [evil, 1], "average": evil},
                     "played": [{"title": evil, "hours": 5}], "rarest": [{"title": evil, "game": evil, "share": 2, "icon": "javascript:alert(1)"}], "rated": {"movie": [{"title": evil, "score": 9}], evil: [{"title": "x", "score": 9}]}}, parts={**ALL, **{k: True for k in ("played", "rarest", "rates", "genres", "rated", "langs", "banner")}, "order": [evil, "langs"]})
        page = self.ask("GET", "/u/evil")[1]
        self.assertIsNone(re.search(r"<script|javascript:|evil\.example|kept\?", page), page)
        tags = []
        reader = HTMLParser()
        reader.handle_starttag = reader.handle_startendtag = lambda tag, attrs: tags.append((tag, dict(attrs)))
        reader.feed(page)
        self.assertEqual([t for t in tags if t[0] == "script" or any(a.startswith("on") for a in t[1]) or t[1].get("src") == "x"], [])
        self.assertGreater(len(tags), 20)
        rule = self.head["Content-Security-Policy"]
        self.assertIn("default-src 'none'", rule)
        self.assertNotIn("script-src", rule)
        self.assertNotIn("unsafe", rule)
        self.assertNotIn("\u202e", json.dumps(self.someone("turned", "all", name="abc\u202edef")[1], ensure_ascii=False))

    def test_pictures_and_links_only_lead_to_the_catalogues(self):
        self.someone("lists", "all", data={"loved": [{"title": f"T{i}", "poster": u, "url": u} for i, u in enumerate(("http://image.tmdb.org/a.jpg", "https://image.tmdb.org.evil.example/a", "https://evil-tmdb.org/a", "https://a@image.tmdb.org/a", "https://image.tmdb.org:444/a", "data:image/png;base64,AA"))] + [{"title": "x"}] * 40})
        d = self.ask("GET", "/api/people/get?handle=lists")[1]
        self.assertEqual((len(d["loved"]), {t["poster"] + t["url"] for t in d["loved"]}), (24, {""}))
        import images
        found = re.search(r"PICTURES = \[(.*?)\]", (SERVICE / "clean.js").read_text("utf-8"), re.S)[1]
        self.assertEqual(sorted(re.findall(r'"([^"]+)"', found)), sorted(images.HOSTS))                 # the same list as in the app

    def test_the_picture(self):
        token, me, _ = self.someone("face", "link")
        key = me["link"].rsplit("/", 1)[1]
        self.assertEqual(self.ask("GET", f"/api/people/face?handle=face&key={key}")[1], base64.b64decode(JPG))
        self.assertEqual(self.head["Content-Type"], "image/jpeg")
        self.assertEqual(self.ask("GET", "/api/people/face?handle=face")[0], 404)
        for bad in (base64.b64encode(b"<svg onload=alert(1)>" * 20).decode(), "not base64!", "A" * 300_000, 5):
            self.ask("POST", "/api/people/me", {"face": bad}, token)
            self.assertEqual(self.ask("GET", f"/api/people/face?handle=face&key={key}")[0], 404)

    def test_the_wide_picture(self):
        token, me, sub = self.someone("wide", "link", parts={**ALL, "banner": True}, wide=JPG)
        key = me["link"].rsplit("/", 1)[1]
        self.assertRegex(me["wide"], r"^[\w-]{12}$")
        got = self.ask("GET", f"/api/people/get?handle=wide&key={key}")[1]
        self.assertEqual(self.ask("GET", got["wide"])[1], base64.b64decode(JPG))
        self.assertEqual(self.ask("GET", "/api/people/banner?handle=wide")[0], 404)                     # not without the link
        self.assertEqual(self.ask("POST", "/api/people/me", {"name": "Rafi"}, token)[1]["wide"], me["wide"])     # nothing said about it: it stays
        self.assertIn(h_(got["wide"]), self.ask("GET", f"/u/wide/{key}")[1])
        for change in ({"wide": "not a picture"}, {"wide": base64.b64encode(b"<svg>" * 100).decode()}, {"parts": {**ALL, "banner": False}, "wide": JPG}, {"mode": "off"}):
            self.ask("POST", "/api/people/me", {"mode": "link", "parts": {**ALL, "banner": True}, "wide": JPG}, token)
            self.assertEqual(self.ask("POST", "/api/people/me", change, token)[1]["wide"], "", change)
            self.assertEqual(self.dump()["banners"], [])
        self.ask("POST", "/api/people/me", {"mode": "link", "parts": {**ALL, "banner": True}, "wide": JPG}, token)
        self.ask("DELETE", "/api/people/me", token=token)
        self.assertEqual(self.dump()["banners"], [])

    def test_the_parts_stand_in_the_order_of_the_person(self):
        some = {"numbers": True, "loved": True, "played": True, "rarest": True, "rates": True, "genres": True, "rated": True, "langs": True, "feats": True}
        data = {**DATA, "loved": [{**FILM, "score": 9.54}], "played": [{"title": "Hades", "kind": "game", "hours": 210.44}], "rarest": [{"title": "One in a hundred", "game": "Hades", "share": 1.04}, {"title": "No number", "game": "Hades"}],
                "rates": {"hist": [0, 0, 0, 0, 0, 0, 1, 2, 3, 4], "average": 9.02}, "genres": [{"label": "Drama", "n": 9}], "rated": {"movie": [{**FILM, "score": 10}], "evil": [FILM]}, "langs": [{"label": "Spanish", "n": 12345}]}
        token, _, _ = self.someone("order", "all", data=data, parts={**some, "order": ["langs", "rates", "evil", "rates", "banner", "loved", "played", "rarest", "feats", "genres", "rated", "lately", "plan", "numbers"]})
        page = self.ask("GET", "/u/order")[1]
        for text in ("9.5<", "210 hours", "1% ", "out of 10 ratings", "12,345", "All 57 achievements"):
            self.assertIn(text.strip(), page)
        self.assertNotIn("No number", page)
        at = [page.index(f"<h2>{t}</h2>") for t in ("Languages, in XP", "How Rafi rates", "Loved most", "Most played", "Rarest achievements", "Achievements by game", "Watches most", "Best rated")]
        self.assertEqual(at, sorted(at))
        self.ask("POST", "/api/people/me", {"parts": {k: False for k in some}}, token)
        self.assertEqual(set(self.ask("GET", "/api/people/get?handle=order")[1]) & set(some), set())

    def test_an_older_otium_says_nothing_about_what_it_does_not_know(self):
        _, me, _ = self.someone("older", "link")
        self.assertEqual(set(me["parts"]), set(ALL))

    def lists(self, token, what, tiles, stamp="s" * 12):
        return self.ask("POST", "/api/people/me", {"lists": {what: {"stamp": stamp, "tiles": tiles}}}, token)[1]

    def test_whole_lists_and_one_title_as_they_have_it(self):
        some = {"loved": True, "lists": True, "rated": True, "played": True, "lately": True, "plan": True, "feats": True}
        token, me, _ = self.someone("lister", "link", parts=some)
        films = [{**FILM, "title": f"Film {n:03}", "ref": f"movie-{n:010}", "score": n % 10 + 1, "state": "planned" if n % 5 == 0 else "completed", "day": "2026-12-20", "year": 1900 + n, "genres": ["Drama", EVIL]} for n in range(130)]
        self.assertEqual(self.lists(token, "movie", films)["lists"], {"movie": "s" * 12})
        self.lists(token, "game", [{"title": "Hades", "kind": "game", "ref": "game-0123456789", "hours": 210.4, "state": "in_progress"}, {**FILM, "title": "Not a game"}])
        self.lists(token, "feats", [{"title": "Hades", "kind": "game", "ref": "game-0123456789", "done": 2, "total": 4, "all": [{"title": "Escaped " + EVIL, "text": "Got out", "share": 12.3, "day": "2026-12-19", "icon": "https://evil.example/x.png"}, {"title": "Second", "share": 50}]}])
        key = me["link"].rsplit("/", 1)[1]
        at, ask = f"/u/lister/{key}", f"handle=lister&key={key}"
        got = self.ask("GET", f"/api/people/get?{ask}")[1]
        self.assertEqual((got["lists"], len(got["shelves"]["movie"]), [t["title"] for t in got["shelves"]["game"]]), ({"movie": 130, "game": 1, "feats": 1}, 24, ["Hades"]))
        page = self.ask("GET", at)[1]
        self.assertIn(f'{at}?of=movie">See all 130', page)
        self.assertIn(f'{at}?title=movie-0000000001"', page)
        first, second = self.ask("GET", f"{at}?of=movie")[1], self.ask("GET", f"{at}?of=movie&page=2")[1]
        self.assertEqual((first.count('class="tile"'), second.count('class="tile"')), (120, 10))
        self.assertIn("Watched <span>104", first)
        self.assertEqual(self.ask("GET", f"{at}?of=movie&show=planned")[1].count('class="tile"'), 26)
        self.assertEqual(self.ask("GET", f"{at}?of=movie&q=film+01")[1].count('class="tile"'), 10)
        sorted_ = self.ask("GET", f"{at}?of=movie&sort=title&show=completed")[1]
        self.assertLess(sorted_.index("Film 001"), sorted_.index("Film 002"))
        self.assertIn("Nothing here with that", self.ask("GET", f"{at}?of=movie&q=" + urllib.parse.quote(EVIL))[1])
        game = self.ask("GET", f"{at}?title=game-0123456789")[1]
        for text in ("210 hours", "Playing", "2<small>of 4", "Got out", "12.3%", "19 December"):
            self.assertIn(text, game)
        film = self.ask("GET", f"{at}?title=movie-0000000007")[1]
        for text in ("8<small>of 10", "Watched", "20 December", "See it on TMDB"):
            self.assertIn(text, film)
        for p in (first, second, sorted_, game, film, self.ask("GET", f"{at}?of=movie&sort={urllib.parse.quote(EVIL)}&show={urllib.parse.quote(EVIL)}&q={urllib.parse.quote(EVIL)}")[1]):
            self.assertNotIn(EVIL, p)
            self.assertNotIn("evil.example", p)
        self.assertEqual(self.ask("GET", f"/api/people/title?{ask}&title=game-0123456789")[1]["title"]["done"], 2)
        self.assertEqual(len(self.ask("GET", f"/api/people/list?{ask}&of=movie")[1]["tiles"]), 130)
        for way in ("/u/lister?of=movie", "/u/lister?title=movie-0000000007", "/api/people/list?handle=lister&of=movie", "/api/people/title?handle=lister&title=movie-0000000007", f"{at}?of=evil", f"{at}?title=evil", f"{at}?title=movie-9999999999", f"/api/people/list?{ask}&of=evil"):
            self.assertEqual(self.ask("GET", way)[0], 404, way)                     # not without the link, and nothing that is not there

    def test_what_is_switched_off_leaves_the_whole_lists_too(self):
        some = {"loved": True, "lists": True, "rated": True, "played": True, "lately": True, "plan": True, "feats": True}
        token, _, _ = self.someone("less", "all", parts=some)
        film, game = {**FILM, "ref": "movie-0123456789", "score": 9, "state": "completed", "day": "2026-12-20"}, {"title": "Hades", "kind": "game", "ref": "game-0123456789", "hours": 21, "state": "completed"}
        send = lambda: [self.lists(token, "movie", [film, {**film, "title": "A plan", "ref": "movie-aaaaaaaaaa", "state": "planned"}]), self.lists(token, "game", [game])]
        self.assertIn('"score":9', send() and self.dump()["lists"][0]["data"])
        for off, gone in (("rated", "score"), ("played", "hours"), ("lately", "2026-12-20"), ("plan", "A plan")):
            self.ask("POST", "/api/people/me", {"parts": {**some, off: False}}, token)
            self.assertEqual(self.dump()["lists"], [], off)                          # at once, whatever the app does next
            send()
            self.assertNotIn(gone, json.dumps(self.dump()["lists"]), off)            # and an app that sends too much is not believed
            self.ask("POST", "/api/people/me", {"parts": some}, token)
            send()
            self.assertIn(gone, json.dumps(self.dump()["lists"]), off)
        self.ask("POST", "/api/people/me", {"parts": {**some, "game": False}}, token)
        self.assertEqual([l["what"] for l in self.dump()["lists"]], ["movie"])
        self.assertEqual(self.lists(token, "game", [game])["lists"].keys(), {"movie"})
        self.assertEqual(self.ask("GET", "/u/less?title=game-0123456789")[0], 404)
        for end in (lambda: self.ask("POST", "/api/people/me", {"parts": {**some, "lists": False}}, token), lambda: self.ask("POST", "/api/people/me", {"mode": "off"}, token), lambda: self.ask("DELETE", "/api/people/me", token=token)):
            self.ask("POST", "/api/people/me", {"mode": "all", "parts": some}, token)
            send()
            self.assertTrue(self.dump()["lists"])
            end()
            self.assertEqual(self.dump()["lists"], [])

    def test_too_much_is_turned_away(self):
        token, _, _ = self.someone("much")
        self.assertEqual(self.ask("POST", "/api/people/me", {"name": "x" * 4_100_000}, token)[0], 413)

    def test_reports_and_the_desk(self):
        token, _, sub = self.someone("reported", "all")
        self.assertIn('name="why"', self.ask("GET", "/report?handle=reported")[1])
        for _ in range(25):
            self.ask("POST", "/report", form={"handle": "reported", "why": "hate", "words": "<b>look</b>"})
        self.ask("POST", "/report", form={"handle": "reported", "why": "not a reason"})
        who = next(p["who"] for p in self.dump()["people"] if p["handle"] == "reported")
        self.assertEqual(sum(r["who"] == who for r in self.dump()["reports"]), 20)
        self.assertEqual(self.ask("POST", "/desk", form={"key": "wrong", "who": who, "act": "down"})[0], 403)
        self.assertEqual(self.ask("GET", "/u/reported")[0], 200)
        page = self.ask("POST", "/desk", form={"key": "d" * 30, "who": who, "act": "down"})[1]
        self.assertIn("&lt;b&gt;look", page)
        self.assertEqual((self.ask("GET", "/u/reported")[0], self.ask("GET", "/api/people/me", token=token)[1]["down"], self.ask("POST", "/api/people/me", {"name": "x"}, token)[0]), (404, True, 403))
        self.ask("DELETE", "/api/people/me", token=token)                     # deleting and coming back does not undo it
        again = self.ask("POST", "/api/people/signin", {"id_token": self.note(sub=sub), "nonce": NONCE})[1]
        self.assertTrue(again["me"]["down"])
        self.assertEqual(next(p for p in self.dump()["people"] if p["who"] == who)["data"], "{}")

    def test_signing_out_closes_one_pc_only(self):
        a, _, sub = self.someone("two-pcs")
        b = self.ask("POST", "/api/people/signin", {"id_token": self.note(sub=sub), "nonce": NONCE})[1]["token"]
        self.ask("POST", "/api/people/out", {}, a)
        self.assertEqual((self.ask("GET", "/api/people/me", token=a)[0], self.ask("GET", "/api/people/me", token=b)[0]), (401, 200))

    def test_what_is_not_there(self):
        self.assertEqual([self.ask(*a)[0] for a in (("GET", "/api/people/nothing"), ("GET", "/api/people/signin"), ("POST", "/api/people/find", {}), ("DELETE", "/u/abc"), ("GET", "/api/people/__proto__"), ("GET", "/api/people/constructor"))], [404, 405, 405, 405, 404, 404])


if __name__ == "__main__":
    unittest.main()
