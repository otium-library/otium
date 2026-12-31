"""Your profile online, the whole way: the real engine, the real service with its real statements, and a stand-in for Google. Nothing leaves this PC."""
import json
import socket
import time
import unittest
import urllib.parse
import urllib.request
from unittest import mock

from test_app import SAFE, Clean
from test_people import NEW, start, stop

import accounts as A  # noqa: E402
import actions as D  # noqa: E402
import cloud  # noqa: E402
import core  # noqa: E402
import feats  # noqa: E402
import images  # noqa: E402
import me  # noqa: E402
import online as O  # noqa: E402
import others as X  # noqa: E402
import prefs  # noqa: E402
import recent  # noqa: E402

FACE = "face-1700000000001.jpg"
TITLES = [{"medium": "movie", "title": "Loved One", "year": 2001, "status": "completed", "rating": 10, "notes": "MY SECRET NOTE", "genres": ["Drama"], "poster": "https://image.tmdb.org/t/p/w500/a.jpg", "url": "https://www.themoviedb.org/movie/1", "ids": {"tmdb": 1}, "dates": {"finished": "2026-12-01"}},
          {"medium": "movie", "title": "Hidden One", "year": 2002, "status": "completed", "rating": 10, "ids": {"tmdb": 2}, "dates": {"finished": "2026-12-02"}},
          {"medium": "anime", "title": "Not For A Page", "year": 2003, "status": "completed", "rating": 10, "genres": ["Hentai"], "ids": {"anilist": 3}},
          {"medium": "tv", "title": "Planned One", "year": 2004, "status": "planned", "ids": {"tmdb": 4}},
          {"medium": "game", "title": "Played One", "year": 2005, "status": "completed", "ids": {"steam": 10}, "extra": {"playtime_hours": 1000}}]


@unittest.skipUnless(SAFE and NEW, "needs a Node with a database in it, and a temporary folder")
class Online(Clean):
    @classmethod
    def setUpClass(cls):
        cls.run_, ports = start()
        cls.at, cls.google = (f"http://127.0.0.1:{ports[k]}" for k in ("at", "google"))
        cls.n = 5000

    @classmethod
    def tearDownClass(cls):
        stop(cls.run_)

    def setUp(self):
        super().setUp()
        self.nowhere.stop()
        self.addCleanup(self.nowhere.start)
        for p in (O.TOKEN, O.FILE, me.FILE):
            p.unlink(missing_ok=True)
        O.NOW.update(mark=None, trying=None, busy=False, problem="", again=False, later=0)
        for m in (mock.patch.object(A, "DOOR", self.at), mock.patch.object(cloud, "APP_ID", "APP"), mock.patch.dict(cloud.GOOGLE, {"door": self.google + "/auth", "token": self.google + "/token"}), mock.patch.object(feats, "page", self.game)):
            m.start()
            self.addCleanup(m.stop)
        self.trophy = {"done": 3, "total": 4, "unsure": False, "note": "", "feats": [{"title": "Rare Thing", "done": True, "share": 1.5}, {"title": "Common", "done": True, "share": 60}, {"title": "MISSING ONE", "done": False, "share": 0.1}]}
        self.site("steam", TITLES[-1])
        self.site("simkl", *TITLES[:-1])
        hidden = next(i["id"] for i in core.load_json(core.LIBRARY)["items"] if i["title"] == "Hidden One")
        D.do({"op": "remove", "id": hidden}, {}.get, lambda *_: None)
        self.assertTrue(D.item(hidden)["hidden"])
        core.save_config({"profile": {"name": "Åsa Test", "bio": "A line about me"}})
        prefs.PICTURES.mkdir(parents=True, exist_ok=True)
        (prefs.PICTURES / FACE).write_bytes(b"\xff\xd8" + b"\xff\xe1\x00\x0cEXIF-HOME!" + b"\xff\xdb\x00\x04ab" + b"\xff\xda" + b"x" * 300)
        A._config(prefs.set_who({"pic": FACE}))

    def game(self, q, lib):
        self.asked = q
        return self.trophy

    def signin(self, sub=None):
        type(self).n += 1
        url = O.act({"op": "signin"}, 8765)["url"] + f"&as={sub or self.n}"
        self.assertEqual(urllib.parse.parse_qs(urllib.parse.urlsplit(url).query)["scope"], ["openid"])         # nothing but the number of the account
        with mock.patch.object(urllib.request.HTTPRedirectHandler, "redirect_request", lambda *a, **k: None):
            try:
                urllib.request.build_opener().open(url)
            except urllib.error.HTTPError as e:
                with e:
                    back = e.headers["Location"]
        q = dict(urllib.parse.parse_qsl(urllib.parse.urlsplit(back).query))
        self.assertTrue(O.mine(q))
        O.end(q)
        return str(self.n)

    def dump(self):
        with urllib.request.urlopen(self.at + "/dump") as r:
            return json.load(r)

    def there(self):
        """The whole page as a browser gets it, or None."""
        try:
            with urllib.request.urlopen(O.page()["link"] or self.at + "/u/" + O.page()["handle"]) as r:
                return r.read().decode()
        except urllib.error.HTTPError as e:
            e.close()
            return None

    def show(self, handle, mode="link", kinds=("numbers", "feats", "loved", "lately", "face")):
        O.act({"op": "set", "name": handle, "value": mode, "kinds": [*kinds, *(k for k, *_ in O.KINDS)]}, 1)

    def test_the_way_from_nothing_to_a_page(self):
        p = O.page()
        self.assertEqual((p["offered"], p["on"], p["mode"], p["suggest"]), (True, False, "off", "asa-test"))
        self.signin()
        self.assertEqual((O.page()["on"], O.page()["mode"], O.page()["link"]), (True, "off", ""))
        O.send()
        self.assertEqual(self.dump()["people"][-1]["data"], "{}")                     # signed in is not yet shown
        self.show("asa-test")
        page = self.there()
        for text in ("Åsa Test", "A line about me", "Loved One", "Rated </span>10<", "3 of 4", "Rarest: Rare Thing, 1.5% have it", "1,000", "1 December"):
            self.assertIn(text, page)

    def test_what_must_never_leave(self):
        core.save_config({**core.load_config(), "steam": {"steamid64": "76561190000000001", "api_key": "KEY"}})
        self.signin()
        self.show("never", "all", [k for k, *_ in O.PARTS])
        everything = json.dumps(self.dump()["people"][-1], ensure_ascii=False)
        self.assertIn("Planned One", everything)
        for text in ("SECRET NOTE", "Hidden One", "Not For A Page", "MISSING ONE", "7656119", "KEY"):
            self.assertNotIn(text, everything)
        import base64
        self.assertNotIn(b"EXIF-HOME", base64.b64decode(self.dump()["people"][-1]["face"]))
        self.assertTrue(self.dump()["people"][-1]["face"])

    def test_a_title_you_keep_off_it(self):
        self.signin()
        self.show("kept-off", "all", [k for k, *_ in O.PARTS])
        ref = next(i["id"] for i in core.load_json(core.LIBRARY)["items"] if i["title"] == "Loved One")
        O.act({"op": "apart", "id": ref, "on": True}, 1)
        self.assertEqual(([a["label"] for a in O.page()["apart"]], O.NOW["again"]), (["Loved One"], True))
        O.send()
        self.assertNotIn("Loved One", json.dumps(self.dump()["people"][-1]))
        O.act({"op": "apart", "id": ref, "on": False}, 1)
        O.send()
        self.assertIn("Loved One", self.there())
        self.assertRaises(ValueError, O.act, {"op": "apart", "id": "nothing", "on": True}, 1)

    def ref(self, title):
        return next(i["id"] for i in core.load_json(core.LIBRARY)["items"] if i["title"] == title)

    def test_what_you_put_first(self):
        self.signin()
        self.show("first-ones", "all")
        for title in ("Played One", "Planned One"):
            O.act({"op": "front", "id": self.ref(title), "on": True}, 1)
        O.send()
        loved = lambda: [t["title"] for t in X._get("profile:first-ones")["loved"]]
        self.assertEqual(loved(), ["Planned One", "Played One", "Loved One"])            # rated or not; the last one put first is the first
        self.assertEqual([a["label"] for a in O.page()["front"]], ["Planned One", "Played One"])
        O.act({"op": "apart", "id": self.ref("Planned One"), "on": True}, 1)             # kept off is no longer first
        O.act({"op": "front", "id": self.ref("Played One"), "on": False}, 1)
        O.send()
        self.assertEqual((loved(), O.page()["front"]), (["Loved One"], []))

    def test_everything_on_it_in_your_order(self):
        self.signin()
        order = ["lately", "rates", "played", "numbers", "loved", "rarest", "feats", "genres", "rated", "plan", "langs"]
        O.act({"op": "set", "name": "all-of-it", "value": "all", "kinds": [k for k, *_ in (*O.PARTS, *O.KINDS)], "rows": order}, 1)
        self.assertEqual([p["key"] for p in O.page()["parts"]], order[:5] + ["lists"] + order[5:] + ["banner", "face"])       # a part that is new stands after its usual neighbour
        d = X.page({"key": "profile:all-of-it"}, core.load_json(core.LIBRARY))
        self.assertEqual([p.get("title") or (p.get("row") or {}).get("title") for p in d["parts"]], ["Lately", "How Åsa Test rates", "Most played", None, "Loved most", "Films", "Series", "Games", "Rarest achievements", "Achievements by game", "Watches most", "Best rated films", "Wants to get to"])
        by = {p.get("title") or (p.get("row") or {}).get("title"): p for p in d["parts"]}
        self.assertEqual((by["How Åsa Test rates"]["hist"][9], by["How Åsa Test rates"]["count"], by["Most played"]["row"]["tiles"][0]["sub"], by["Lately"]["row"]["tiles"][0]["given"]), (1, 1, "1,000 hours", 10))
        self.assertEqual([(t["title"], t["sub"], t["meta"]) for t in by["Rarest achievements"]["tiles"]], [("Rare Thing", "Played One", "1.5%")])
        O.act({"op": "set", "kinds": ["lately", "loved"]}, 1)                            # the order stays, and nothing of the ratings map is left
        self.assertEqual([p["key"] for p in O.page()["parts"]][:3], order[:3])
        kept = json.loads(self.dump()["people"][-1]["data"])
        self.assertEqual(set(kept) & {k for k, *_ in O.PARTS}, {"lately", "loved"})
        self.assertNotIn("score", kept["lately"][0])

    def test_your_own_banner(self):
        wide = "banner-1700000000002.jpg"
        (prefs.PICTURES / wide).write_bytes(b"\xff\xd8" + b"\xff\xe1\x00\x0cEXIF-HOME!" + b"\xff\xdb\x00\x04ab" + b"\xff\xda" + b"w" * 900)
        A._config(prefs.set_who({"banner": wide}))
        self.signin()
        self.show("banner-one", "all")                                                    # "banner" was not among them
        self.assertEqual(self.dump()["banners"], [])
        with mock.patch.dict(O.USUAL), mock.patch.object(O, "_ask", wraps=O._ask) as ask:
            self.show("banner-one", "all", ["loved", "banner"])
            self.show("banner-one", "all", ["banner"])
            self.assertEqual(["wide" in c.args[2] for c in ask.call_args_list if c.args[0] == "POST"], [True, False])     # it is large, so it goes once
        d = X.page({"key": "profile:banner-one"}, {"items": []})
        self.assertTrue(images.allowed(d["art"]))
        got = images._download(d["art"])[0]
        self.assertTrue(got.endswith(b"w" * 900))
        self.assertNotIn(b"EXIF-HOME", got)
        self.show("banner-one", "all", ["loved"])
        self.assertEqual((self.dump()["banners"], X.page({"key": "profile:banner-one"}, {"items": []})["art"]), ([], ""))

    def test_a_choice_from_before_the_banner(self):
        old = {"numbers": True, "loved": True, "face": True}
        self.assertTrue(O._on(old, "banner"))                                             # a scene, as it always was
        A._config(prefs.set_who({"banner": "off"}))
        self.assertFalse(O._on(old, "banner"))
        self.assertFalse(O._on(old, "rated"))                                             # and nothing new without a yes

    def test_a_switch_takes_it_away_there(self):
        self.signin()
        self.show("switches")
        self.assertIn("Loved One", self.there())
        self.show("switches", kinds=["numbers"])
        page = self.there()
        self.assertNotIn("Loved One", page)
        self.assertNotIn("Rare Thing", page)
        self.show("switches", kinds=[])
        self.assertFalse(any(p["on"] for p in O.page()["parts"]))
        O.send()
        self.assertNotIn("Films watched", self.there())                               # all off stays all off

    def test_only_a_change_is_sent(self):
        self.signin()
        self.show("quiet")
        with mock.patch.object(O, "_ask", wraps=O._ask) as ask:
            O.send()
            self.assertEqual([c.args[0] for c in ask.call_args_list], ["GET"])
            D.do({"op": "set", "id": next(i["id"] for i in core.load_json(core.LIBRARY)["items"] if i["title"] == "Planned One"), "rating": 10}, {}.get, lambda *_: None)
            O.send()
            self.assertEqual([c.args[0] for c in ask.call_args_list], ["GET", "GET", "POST"])
        self.assertIn("Planned One", self.there())

    def test_a_game_that_is_private_on_steam_stays_private(self):
        self.trophy = {**self.trophy, "note": "This game is marked as private on Steam, so Steam does not say what you have in it."}
        self.signin()
        self.show("private-game")
        self.assertNotIn("3 of 4", self.there())

    def steam(self, answer):
        """A Steam key is there, and `answer` is what Steam says about your part of a game."""
        core.save_config({**core.load_config(), "steam": {"steamid64": "76561190000000001", "api_key": "KEY"}})
        m = mock.patch.object(feats, "_mine", answer)
        m.start()
        self.addCleanup(m.stop)

    def own_(self):
        """What the service keeps of the person who is signed in here, and of nobody else."""
        d = self.dump()
        who = next(p["who"] for p in d["people"] if p["handle"] == O.page()["handle"])
        return {k: [x for x in some if x.get("who") == who] for k, some in d.items()}

    def test_a_private_game_is_nowhere_on_it(self):
        def private(*_):
            raise RuntimeError("HTTP 403")
        self.steam(private)
        self.addCleanup(lambda: [f.unlink() for f in feats.FOLDER.glob("10.json")])
        self.signin()
        self.show("nowhere", "all", [k for k, *_ in O.PARTS])
        self.assertNotIn("Played One", json.dumps(self.own_()))                      # Steam was not asked yet: it waits
        self.assertTrue(O.NOW["check"])
        games = [i for i in core.load_json(core.LIBRARY)["items"] if i["medium"] == "game"]
        self.assertTrue(feats.ask_private(games))
        self.assertEqual(list(feats.private(games).values()), [True])
        O.send()
        self.assertFalse(O.NOW["check"])
        self.assertNotIn("Played One", json.dumps(self.own_()))                      # and private is what it said
        next(iter(feats.FOLDER.glob("10.json"))).unlink()
        with mock.patch.object(feats, "_mine", lambda *_: {}):
            self.assertTrue(feats.ask_private(games))
        O.send()
        self.assertIn("Played One", json.dumps(self.own_()))

    def test_whole_lists(self):
        self.signin()
        parts = [k for k, *_ in O.PARTS]
        self.show("everything", "all", parts)
        there = lambda: {l["what"]: json.loads(l["data"]) for l in self.own_()["lists"]}
        self.assertEqual({k: [t["title"] for t in v] for k, v in there().items()}, {"movie": ["Loved One"], "tv": ["Planned One"], "game": ["Played One"], "feats": ["Played One"]})
        self.assertNotIn("MISSING ONE", json.dumps(there()))
        O.act({"op": "set", "kinds": [*parts, "movie", "game"]}, 1)                  # series are switched off
        self.assertEqual(set(there()), {"movie", "game", "feats"})
        self.assertEqual({k["key"]: k["on"] for k in O.page()["kinds"]}["tv"], False)
        self.show("everything", "all", [k for k in parts if k not in ("rated", "played", "lately", "plan", "loved", "feats")])
        self.assertEqual(set(there()), {"movie", "game"})
        for word in ("score", "hours", "2026-12-01"):
            self.assertNotIn(word, json.dumps(there()))
        self.show("everything", "all", [k for k in parts if k != "lists"])
        self.assertEqual(set(there()), {"feats"})
        self.assertNotIn("everything?of=movie", self.there())

    def test_only_the_list_that_changed_is_sent(self):
        self.signin()
        self.show("some-lists", "all", [k for k, *_ in O.PARTS])
        D.do({"op": "set", "id": self.ref("Planned One"), "rating": 7}, {}.get, lambda *_: None)
        with mock.patch.object(O, "_ask", wraps=O._ask) as ask:
            O.send()
        self.assertEqual([set(c.args[2]["lists"]) for c in ask.call_args_list if len(c.args) > 2 and "lists" in (c.args[2] or {})], [{"tv"}])
        with mock.patch.object(O, "PARCEL", 10):                                      # each in its own parcel
            O.act({"op": "set", "value": "off"}, 1)
            O.act({"op": "set", "value": "all"}, 1)
        self.assertEqual(len(self.own_()["lists"]), 4)

    def test_the_lists_and_a_title_in_the_app(self):
        self.signin()
        self.show("app-lists", "link", [k for k, *_ in O.PARTS])
        lib, key = core.load_json(core.LIBRARY), "profile:" + O.page()["link"].split("/u/")[1].replace("/", ":")
        d = X.page({"key": key}, lib)
        rows = {p["row"]["title"]: p["row"] for p in d["parts"] if p.get("row")}
        film = rows["Films"]["tiles"][0]
        q = dict(urllib.parse.parse_qsl(film["theirs"]))
        self.assertEqual(q["key"], key)
        got = X.theirs(q, lib)
        self.assertEqual((got["title"], [(f["label"], f["value"].removesuffix(" 2026")) for f in got["facts"]], got["own"]["id"]), ("Loved One", [("Rating", "10"), ("State", "Watched"), ("Finished", "1 December")], self.ref("Loved One")))
        self.assertIn("you gave it 10", got["you"])
        game = X.theirs(dict(urllib.parse.parse_qsl(rows["Most played"]["tiles"][0]["theirs"])), {"items": []})
        self.assertEqual(([f["title"] for f in game["feats"]], game["done"], game["you"]), (["Rare Thing", "Common"], 3, "It is not in your library."))
        rare = next(p for p in d["parts"] if p["kind"] == "rarest")["tiles"][0]
        self.assertEqual(rare["theirs"], rows["Most played"]["tiles"][0]["theirs"])
        lists = X.listing({"key": key, "of": "movie"}, lib)
        self.assertEqual((lists["title"], [t["title"] for t in lists["tiles"]], lists["more"]), ("Films of \u00c5sa Test", ["Loved One"], False))
        for wrong in ({"key": key, "of": "tv", "q": "nothing like it"}, ):
            self.assertEqual(X.listing(wrong, lib)["tiles"], [])
        self.assertIn("error", X.listing({"key": "profile:app-lists", "of": "movie"}, lib))      # not without the link
        self.assertIn("error", X.theirs({"key": "profile:app-lists", "title": q["title"]}, lib))
        self.assertIn("error", X.theirs({"key": key, "title": "movie-9999999999"}, lib))
        self.assertRaises(ValueError, X.listing, {"key": key, "of": "evil"}, lib)

    def test_a_long_list_is_narrowed_and_sorted_here(self):
        all_ = [{"title": f"T{n:03}", "kind": "movie", "score": n % 10 + 1, "year": 2100 - n, "state": "completed" if n % 2 else "planned", "genres": ["Drama"] if n % 3 else ["Comedy"], "ref": f"movie-{n:010}"} for n in range(400)]
        with mock.patch.object(O, "_ask", return_value={"handle": "long", "name": "Long", "tiles": all_}) as ask:
            go = lambda **q: X.listing({"key": "profile:long-one", "of": "movie", **q}, {"items": []})
            one = go()
            self.assertEqual((len(one["tiles"]), one["more"], one["note"], [g["key"] for g in one["groups"]]), (150, True, "400 titles", ["status", "genre", "sort"]))
            self.assertEqual((len(go(page=3)["tiles"]), go(page=3)["more"], len(go(pages=3)["tiles"])), (100, False, 400))
            self.assertEqual((go(status="planned")["note"], go(genre="Comedy")["note"], go(q="t00")["note"], go(sort="rating")["tiles"][0]["given"], go(sort="year")["tiles"][0]["title"]), ("200 titles", "134 titles", "10 titles", 10, "T000"))
            self.assertEqual(ask.call_count, 1)                                       # asked once, not for every page

    def test_another_pc_of_yours_agrees(self):
        sub = self.signin()
        self.show("two-of-them")
        first = O.TOKEN.read_bytes(), O.FILE.read_bytes()
        O.TOKEN.unlink()
        O.FILE.unlink()
        self.signin(sub)
        self.assertEqual((O.page()["handle"], O.page()["mode"]), ("two-of-them", "link"))
        O.act({"op": "set", "value": "off"}, 1)
        O.TOKEN.write_bytes(first[0])
        O.FILE.write_bytes(first[1])
        O.send()                                                                      # the first PC hears of it and does not switch it on again
        self.assertEqual((O.page()["mode"], self.there()), ("off", None))

    def test_deleting(self):
        self.signin()
        self.show("to-delete")
        O.act({"op": "erase"}, 1)
        self.assertNotIn("to-delete", json.dumps(self.dump()))
        self.assertEqual((O.page()["on"], O.page()["mode"]), (False, "off"))

    def test_signed_out_elsewhere(self):
        self.signin()
        core.save_json(O.TOKEN, {"token": "x" * 43})
        O._quietly()
        self.assertEqual((O.page()["on"], O.page()["problem"]), (False, "You were signed out. Sign in again."))

    def test_somebody_elses_answer_is_not_taken(self):
        O.act({"op": "signin"}, 8765)
        for q in ({"state": "x", "code": "1"}, {"code": "1"}, {}):
            self.assertFalse(O.mine(q))
            self.assertRaises(ValueError, O.end, q)

    def test_an_address_that_is_taken_says_so(self):
        self.signin()
        self.show("only-one")
        O.TOKEN.unlink()
        self.signin()
        with self.assertRaisesRegex(RuntimeError, "Somebody else"):
            self.show("only-one")
        with self.assertRaisesRegex(RuntimeError, "3 to 24"):
            self.show("x")

    def test_when_the_service_is_away(self):
        self.signin()
        with mock.patch.object(A, "DOOR", "http://127.0.0.1:9"), mock.patch.object(A, "away", lambda: A.Away("cannot be reached")):
            O._quietly()
        self.assertIn("cannot be reached", O.page()["problem"])
        self.assertTrue(O.page()["on"])
        self.assertGreater(O.NOW["later"], time.time())                     # looked at again soon, not in six hours

    def test_the_words_say_what_is_wrong(self):
        with mock.patch.object(socket, "create_connection"):
            self.assertIn("Your internet works", str(A.away()))
        with mock.patch.object(socket, "create_connection", side_effect=OSError):
            self.assertIn("no internet", str(A.away()))

    def test_nobody_signs_in_for_nothing(self):
        with mock.patch.object(A, "DOOR", "http://127.0.0.1:9"), mock.patch.object(A, "away", lambda: A.Away("cannot be reached")):
            with self.assertRaisesRegex(RuntimeError, "cannot be reached"):
                O.act({"op": "signin"}, 8765)
            with self.assertRaisesRegex(RuntimeError, "cannot be reached"), mock.patch.object(A, "app_id", lambda s: ""):
                A.signin_begin("mal", 8765)
        self.assertEqual(O.page()["waiting"], "")

    def test_the_service_goes_away_after_google_said_yes(self):
        real, silent = O._ask, [True]

        def ask(method, what, *a, **k):
            if what == "signin" and silent[0]:
                raise A.Away("cannot be reached")
            return real(method, what, *a, **k)
        with mock.patch.object(O, "_ask", ask), mock.patch.object(O, "PAUSE", 0.05):
            self.signin()
            self.assertFalse(O.page()["on"])
            self.assertTrue(O.page()["busy"])
            self.assertIn("keeps trying", O.page()["problem"])
            silent[0] = False                                               # it is back: nothing has to be done again
            for _ in range(100):
                if O.page()["on"]:
                    break
                time.sleep(0.05)
            self.assertTrue(O.page()["on"])
            self.assertEqual((O.page()["busy"], O.page()["problem"]), (False, ""))

    def test_it_does_not_try_for_ever_and_can_be_stopped(self):
        with mock.patch.object(O, "_ask", side_effect=A.Away("cannot be reached")), mock.patch.object(O, "PAUSE", 0.02), mock.patch.object(O, "PATIENCE", 0.2):
            self.signin()
            for _ in range(100):
                if not O.page()["busy"]:
                    break
                time.sleep(0.02)
            self.assertIn("Sign in once more", O.page()["problem"])
            self.signin()
            O.act({"op": "cancel"}, 8765)
            time.sleep(0.1)
            self.assertEqual((O.page()["busy"], O.page()["on"]), (False, False))

    # -------------------------------------------------- profiles of other people, in the app

    def seek(self, text, kind="profile"):
        X.SOUGHT.clear()
        for _ in range(40):
            d = X.search({"q": text, "kind": kind, "wait": "2"}, lambda: [])
            if not d["more"]:
                return d
        self.fail("it never ended")

    def found(self, text):
        return [t["title"] for r in self.seek(text)["rows"] for t in r["tiles"]]

    def test_only_who_is_there_for_everybody_is_found(self):
        self.signin()
        self.show("findable-one", "all")
        for text in ("Test", "tes", "findable", "@findable-one"):
            self.assertIn("Åsa Test", self.found(text))
        self.show("findable-one", "link")
        self.assertEqual(self.found("findable-one"), [])
        self.assertEqual(X.page({"key": "profile:findable-one"}, {"items": []}).get("name"), None)
        link = O.page()["link"]
        tile = self.seek(link)["rows"][0]["tiles"][0]                              # with the link in hand it opens
        self.assertEqual((tile["title"], tile["kind"], tile["sub"]), ("Åsa Test", "profile", "@findable-one"))
        self.assertEqual(X.page({"key": tile["key"]}, {"items": []})["link"], link)
        self.assertEqual(self.found(link[:-3] + "xyz"), [])
        self.show("findable-one", "off")
        self.assertEqual(self.found(link), [])
        self.assertIn("no profile here", X.page({"key": tile["key"]}, {"items": []})["error"])

    def test_a_link_goes_to_nobody_else(self):
        self.signin()
        self.show("secret-link", "link")
        link = O.page()["link"]
        with mock.patch.object(X.pages, "search", side_effect=AssertionError("a catalogue was asked")):
            for text in (link, link.split("//")[1], link[:-8], self.at + "/u/"):
                for kind in ("", "movie", "profile"):
                    self.seek(text, kind)
        recent.act({"op": "clear"})
        recent.act({"op": "keep", "value": link, "key": "profile:secret-link:x", "kind": "profile"})
        self.assertEqual(recent.load(), {"words": [], "opened": []})

    def test_the_page_of_somebody_in_the_app(self):
        self.signin()
        self.show("in-the-app", "all")
        d = X.page({"key": "profile:in-the-app"}, core.load_json(core.LIBRARY))
        self.assertEqual((d["name"], d["bio"], d["line"], d["own"]), ("Åsa Test", "A line about me", "@in-the-app", True))
        self.assertEqual([p["kind"] for p in d["parts"]], ["numbers", "row", "row", "row"])
        rows = {p["row"]["title"]: p["row"]["tiles"] for p in d["parts"] if p["kind"] == "row"}
        self.assertEqual(list(rows), ["Loved most", "Achievements by game", "Lately"])
        self.assertEqual((rows["Achievements by game"][0]["sub"], rows["Achievements by game"][0]["progress"]), ("3 of 4", 0.75))
        one = rows["Loved most"][0]
        self.assertEqual((one["title"], one["given"], one["key"], one["mine"]), ("Loved One", 10, "tmdb-movie-1", True))
        self.assertNotIn("id", X.page({"key": "profile:in-the-app"}, {"items": []})["parts"][1]["row"]["tiles"][0])
        self.assertTrue(rows["Lately"][0]["sub"].startswith("Finished 1 December"))
        self.assertTrue(images.allowed(d["pic"]))
        self.assertTrue(images._download(d["pic"])[0].startswith(b"\xff\xd8"))
        self.assertFalse(images.allowed(self.at + "/api/people/get?handle=in-the-app"))
        with urllib.request.urlopen(d["report"]) as r:
            self.assertIn("Report Åsa Test", r.read().decode())

    def test_profiles_stand_beside_the_titles(self):
        self.signin()
        self.show("beside", "all")
        titles = {"q": "", "rows": [{"title": n, "tiles": []} for n in ("In your library", "Movies", "TV")], "more": False, "missing": []}
        with mock.patch.object(X.pages, "search", side_effect=lambda *a: {**titles, "rows": list(titles["rows"])}):
            self.assertEqual([r["title"] for r in self.seek("beside", "")["rows"]], ["In your library", "Movies", "Profiles", "TV"])
            self.assertEqual([r["title"] for r in self.seek("besi", "")["rows"]][-1], "Profiles")
            self.assertNotIn("Profiles", [r["title"] for r in self.seek("beside", "movie")["rows"]])
            with mock.patch.object(O, "_ask", side_effect=A.Away("cannot be reached")):        # the titles do not suffer for it
                self.assertEqual(len(self.seek("beside", "")["rows"]), 3)
                self.assertEqual(self.seek("beside")["problem"], "cannot be reached")

    def test_what_a_stranger_wrote_does_no_harm(self):
        odd = {"handle": "odd", "name": "", "numbers": None, "face": "https://evil.example/x.png", "lately": [{"title": "A", "kind": "movie", "key": "../../x", "day": "2026-13-45", "url": "https://www.imdb.com/title/tt1/"}, {"title": "B", "kind": ""}]}
        with mock.patch.object(O, "_ask", return_value=odd):
            d = X.page({"key": "profile:odd"}, {"items": []})
        self.assertEqual((d["name"], d["pic"]), ("odd", ""))
        a, b = d["parts"][0]["row"]["tiles"]
        self.assertEqual((a.get("key"), a["link"], b.get("key"), b.get("link")), (None, "https://www.imdb.com/title/tt1/", None, None))
        for key in ("", "profile:", "profile:a b", "profile:ok-name:short", "tmdb-movie-1"):
            self.assertIn("error", X.page({"key": key}, {"items": []}))



if __name__ == "__main__":
    unittest.main()
