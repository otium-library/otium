"""What was searched for and opened lately. Nothing here asks the internet."""
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

os.environ["OTIUM_GAMES"] = ""              # and never ask the real service
os.environ["OTIUM_DOOR"] = ""
if "core" not in sys.modules:
    os.environ["EH_HOME"] = tempfile.mkdtemp(prefix="eh-test-")          # never touch a real library
sys.path[:0] = [str(Path(__file__).resolve().parent.parent / "scripts"), str(Path(__file__).resolve().parent.parent)]

import core  # noqa: E402
import pages  # noqa: E402
import recent  # noqa: E402

CARD = {"key": "steam-1", "medium": "game", "title": "Hades", "year": 2020, "poster": "https://x/y.jpg", "ids": {"steam": "1"}, "genres": ["Action"]}


@unittest.skipUnless("eh-test-" in str(core.HOME), "only in a home of its own")
class Recent(unittest.TestCase):
    def setUp(self):
        recent.FILE.unlink(missing_ok=True)

    def keep(self, q, **more):
        return recent.act({"op": "keep", "value": q, **more}, lambda key: CARD if key == "steam-1" else None)

    def test_the_newest_first_and_each_only_once(self):
        for q in ("breaking bad", "Hades", "  Breaking   Bad ", "x"):
            self.keep(q)
        self.assertEqual(recent.words(), ["Breaking Bad", "Hades"])
        for n in range(20):
            self.keep(f"film {n}")
        self.assertEqual(len(recent.words()), recent.WORDS)

    def test_one_can_be_forgotten_and_all_of_them(self):
        self.keep("one two")
        self.keep("three", key="steam-1", kind="game")
        recent.act({"op": "drop", "value": "one two"})
        self.assertEqual(recent.words(), ["three"])
        recent.act({"op": "clear"})
        self.assertEqual(recent.load(), {"words": [], "opened": []})

    def test_what_was_opened_comes_back_as_a_row(self):
        self.keep("had", key="steam-1", kind="game")
        self.keep("had", key="steam-1", kind="game")
        self.keep("nolan", key="person-tmdb-1", kind="person")
        self.keep("gone", key="steam-2", kind="game")                       # nothing is known of it any more
        with mock.patch.object(pages, "library", lambda: {"items": []}):
            got = pages.search({"q": ""})
            self.assertEqual(got["recent"], ["gone", "nolan", "had"])
            self.assertEqual((got["rows"][0]["title"], [t["title"] for t in got["rows"][0]["tiles"]]), ("Lately opened from the search", ["Hades"]))
            self.assertFalse(any(r["title"].startswith("Lately") for r in pages.search({"q": "", "kind": "movie"})["rows"]))

    def test_a_title_stands_there_once_before_and_after_it_was_added(self):
        film = {"key": "tmdb-movie-7", "medium": "movie", "title": "Obsession", "year": 2026, "ids": {"tmdb": "7"}}
        cards = {"steam-1": CARD, "tmdb-movie-7": film, "igdb-9": {**CARD, "key": "igdb-9", "ids": {"igdb": "9"}}, "igdb-8": {**CARD, "key": "igdb-8", "year": 2005, "ids": {"igdb": "8"}}}
        lib = {"items": []}
        with mock.patch.object(pages, "library", lambda: lib):
            def keep(**k):
                recent.act({"op": "keep", "value": "", **k}, cards.get, pages.opened)

            def row(kind=""):
                return next(([t.get("id") or t["key"] for t in r["tiles"]] for r in pages.search({"q": "", "kind": kind})["rows"] if r.get("wipe")), [])
            keep(key="tmdb-movie-7", kind="movie")
            lib["items"].append({"id": "tmdb-7", "medium": "movie", "title": "Obsession", "year": 2026, "ids": {"tmdb": "7"}, "status": "completed", "sources": [], "extra": {}})
            keep(id="tmdb-7", kind="movie")
            for k in ("steam-1", "igdb-9", "igdb-8"):                        # one game from two catalogues, and an older one of the same name
                keep(key=k, kind="game")
            self.assertEqual(len(recent.load()["opened"]), 5)
            self.assertEqual(row(), ["igdb-8", "igdb-9", "tmdb-7"])
            recent.act({"op": "drop", "id": "tmdb-7"}, cards.get, pages.opened)          # both entries of it, or it would come back
            self.assertEqual(row(), ["igdb-8", "igdb-9"])
            recent.act({"op": "drop", "key": "igdb-9"}, cards.get, pages.opened)
            self.assertEqual(row(), ["igdb-8"])
            keep(id="tmdb-7", kind="movie")
            recent.act({"op": "keep", "value": "obsession"})
            recent.act({"op": "clear", "value": "opened", "kind": "game"}, cards.get, pages.opened)
            self.assertEqual((row(), recent.words()), (["tmdb-7"], ["obsession"]))
            recent.act({"op": "clear", "value": "words"}, cards.get, pages.opened)
            self.assertEqual((row(), recent.words()), (["tmdb-7"], []))
            recent.act({"op": "clear", "value": "opened"}, cards.get, pages.opened)
            self.assertEqual(row(), [])

    def test_a_damaged_file_is_no_reason_to_stop(self):
        core.save_json(recent.FILE, {"words": "?", "opened": None})
        self.assertEqual(recent.words(), [])


if __name__ == "__main__":
    unittest.main()
