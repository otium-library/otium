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

    def test_a_damaged_file_is_no_reason_to_stop(self):
        core.save_json(recent.FILE, {"words": "?", "opened": None})
        self.assertEqual(recent.words(), [])


if __name__ == "__main__":
    unittest.main()
