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
        O.act({"op": "set", "name": handle, "value": mode, "kinds": list(kinds)}, 1)

    def test_the_way_from_nothing_to_a_page(self):
        p = O.page()
        self.assertEqual((p["offered"], p["on"], p["mode"], p["suggest"]), (True, False, "off", "asa-test"))
        self.signin()
        self.assertEqual((O.page()["on"], O.page()["mode"], O.page()["link"]), (True, "off", ""))
        O.send()
        self.assertEqual(self.dump()["people"][-1]["data"], "{}")                     # signed in is not yet shown
        self.show("asa-test")
        page = self.there()
        for text in ("Åsa Test", "A line about me", "Loved One", "Gave it 10", "3 of 4", "Rarest: Rare Thing, 1.5% have it", "1,000", "1 December"):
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
        rows = {r["title"]: r["tiles"] for r in d["rows"]}
        self.assertEqual(list(rows), ["Game achievements", "Loved most", "Lately"])
        self.assertEqual((rows["Game achievements"][0]["sub"], rows["Game achievements"][0]["progress"]), ("3 of 4", 0.75))
        one = rows["Loved most"][0]
        self.assertEqual((one["title"], one["sub"], one["key"], one["mine"]), ("Loved One", "Gave it 10", "tmdb-movie-1", True))
        self.assertNotIn("id", X.page({"key": "profile:in-the-app"}, {"items": []})["rows"][1]["tiles"][0])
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
        a, b = d["rows"][0]["tiles"]
        self.assertEqual((a.get("key"), a["link"], b.get("key"), b.get("link")), (None, "https://www.imdb.com/title/tt1/", None, None))
        for key in ("", "profile:", "profile:a b", "profile:ok-name:short", "tmdb-movie-1"):
            self.assertIn("error", X.page({"key": key}, {"items": []}))



if __name__ == "__main__":
    unittest.main()
