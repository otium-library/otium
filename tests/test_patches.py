"""News of the games somebody follows. The sites are played by small stand-ins; nothing here asks the internet."""
import json
import os
import sys
import tempfile
import time
import unittest
from datetime import datetime, timedelta, timezone
from pathlib import Path
from unittest import mock

os.environ["OTIUM_GAMES"] = ""              # and never ask the real service
os.environ["OTIUM_DOOR"] = ""
if "core" not in sys.modules:
    os.environ["EH_HOME"] = tempfile.mkdtemp(prefix="eh-test-")          # never touch a real library
sys.path[:0] = [str(Path(__file__).resolve().parent.parent / "scripts"), str(Path(__file__).resolve().parent.parent)]

import connectors  # noqa: E402
import core  # noqa: E402
import me  # noqa: E402
import notices as N  # noqa: E402
import patches as P  # noqa: E402
import world as W  # noqa: E402


def ago(**k):
    return (datetime.now(timezone.utc) - timedelta(**k)).isoformat(timespec="seconds")


def app(name, n, votes, maker="Someone", genre="Games", **more):
    return {"trackName": name, "trackId": n, "userRatingCount": votes, "sellerName": maker, "primaryGenreName": genre, **more}


APPS = [app("Clash Royale", 1, 900, "Supercell Oy"), app("Clash Royale Guide", 2, 5000), app("Clash Mi", 3, 9000, genre="Utilities"), app("Free Fire: Winterlands", 4, 300), app("Free Fire MAX", 5, 900), app("Call of Duty\u00ae: Mobile", 6, 800)]


def blog(*rows):
    d = {"props": {"pageProps": {"articles": [{"id": i, "title": t, "linkUrl": link, "publishDate": at, "thumbnail": {"imgUrl": "https://clashroyale.inbox.supercell.com/a.jpg"}} for i, t, link, at in rows]}}}
    return f'<html><script id="__NEXT_DATA__" type="application/json">{json.dumps(d)}</script></html>'


@unittest.skipUnless("eh-test-" in str(core.HOME), "only in a home of its own")
class News(unittest.TestCase):
    def setUp(self):
        for f in (P.FILE, me.FILE):
            f.unlink(missing_ok=True)
        self.version = {**APPS[0], "version": "17.4", "currentVersionReleaseDate": ago(days=1), "releaseNotes": "New season\n\n- Balance changes", "trackViewUrl": "https://apps.apple.com/us/app/x/id1?uo=4"}
        self.blog = blog(("a", "December Balance Changes", "/en/games/clashroyale/blog/release-notes/december", ago(hours=5)), ("b", "Elsewhere", "https://bad.example/x", ago(hours=5)))
        self.asked = []

        def get(url, **k):
            self.asked.append(url)
            return {"results": [self.version]} if "lookup" in url else {"results": APPS}
        for p in (mock.patch.object(W, "_get", get), mock.patch.object(connectors, "http", lambda url, **k: self.asked.append(url) or self.blog)):
            p.start()
            self.addCleanup(p.stop)

    def test_only_the_game_that_is_meant(self):
        self.assertEqual(P._phone("Clash Royale"), {"ios": "1", "blog": "clashroyale"})
        self.assertEqual(P._phone("Free Fire"), {"ios": "4"})              # with a season behind its name; "MAX" is another game
        self.assertEqual(P._phone("Call of Duty: Mobile"), {"ios": "6"})
        self.assertIsNone(P._phone("Clash Mi"))                            # not a game
        self.assertIsNone(P._phone("Clash"))

    def test_the_makers_news_stands_for_the_version_of_that_day(self):
        src, rows = P.news("Clash Royale", {})
        self.assertEqual([r["title"] for r in rows], ["December Balance Changes"])         # an address of somebody else is left out
        self.assertTrue(rows[0]["url"].startswith("https://supercell.com/en/games/"))
        self.version["currentVersionReleaseDate"] = ago(days=9)
        P.FILE.unlink()
        self.assertEqual([r["title"] for r in P.news("Clash Royale", {})[1]], ["December Balance Changes", "Version 17.4"])
        n = len(self.asked)
        P.news("Clash Royale", {})
        self.assertEqual(len(self.asked), n)                               # read lately

    def test_a_site_that_is_away_costs_nothing(self):
        P.news("Clash Royale", {})
        with mock.patch.object(P, "read", side_effect=RuntimeError("down")):
            self.assertEqual(len(P.news("Clash Royale", {}, patience=0)[1]), 1)
            with self.assertRaises(RuntimeError):
                P.news("Free Fire", {})

    def test_following_and_what_is_told(self):
        self.assertTrue(P.follow("Clash Royale", {}, True)["ok"])
        P.refresh()
        now = datetime.now()
        self.assertEqual(list(N.updates(P.latest(), now)), [])             # it was there before you followed the game
        self.blog = blog(("c", "New Season", "/en/games/clashroyale/blog/release-notes/season", (datetime.now(timezone.utc) + timedelta(seconds=2)).isoformat()), ("a", "Old", "/en/x", ago(days=2)))
        P.FILE.unlink()
        P.refresh()
        told = list(N.updates(P.latest(), now + timedelta(minutes=1)))
        self.assertEqual([(n["title"], n["kind"]) for n in told], [("Clash Royale: New Season", "updates")])
        self.assertTrue(told[0]["url"].startswith("https://supercell.com/"))
        P.follow("Clash Royale", {}, False)
        self.assertEqual((P.latest(), P.followed()), ([], {}))

    def test_it_reaches_the_list_the_first_time_it_is_looked_at(self):
        s = {"list": [], "told": {}, "first": {}, "known": {}, "best": {}, "counts": {}, "ahead": {}, "albums": [], "artists": {}, "daily": 0}
        row = {"id": "sc-c", "title": "New Season", "game": "Clash Royale", "at": ago(minutes=5), "since": ago(days=1), "url": "https://supercell.com/x", "what": "update"}
        with mock.patch.object(P, "latest", lambda days=45: [row]):
            for _ in range(2):
                N.weigh(s, {"items": []}, {"free": [], "deals": [], "events": []}, {"tell": {"on": True}}, datetime.now())
        self.assertEqual([(n["title"], n["shown"]) for n in s["list"]], [("Clash Royale: New Season", False)])

    def test_steam_says_it_with_a_picture_and_without_its_signs(self):
        item = {"gid": "9", "title": "Update", "date": int(time.time()), "url": "javascript:x", "tags": ["patchnotes"], "contents": "{STEAM_CLAN_LOC_IMAGE}/33/ab12.jpg [b]Hello[/b] , world. https://x.y/z"}
        with mock.patch.object(W, "_get", lambda url, **k: {"appnews": {"newsitems": [item]}}):
            _, rows = P.news("Some Game", {"steam": "730"})
        self.assertEqual((rows[0]["pic"], rows[0]["text"], rows[0]["url"]), ("https://clan.cloudflare.steamstatic.com/images/33/ab12.jpg", "Hello, world.", "https://store.steampowered.com/news/app/730"))


if __name__ == "__main__":
    unittest.main()
