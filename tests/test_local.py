"""The copy for trying a version out takes the library along, and nothing that opens an account."""
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "native"))

import local  # noqa: E402


class Copy(unittest.TestCase):
    def test_no_sign_in_no_key_and_no_account_goes_along(self):
        home = Path(tempfile.mkdtemp(prefix="eh-test-"))
        real, to = home / "real", home / "copy"
        for n in ("library.json", "tiers.json", "online.json", "accounts.json", "outbox.json", "sources/simkl.json", "cache/img/a.jpg", "cache/update/x.exe", "secrets/simkl.json", "cloud/state.json", "notes/n.txt"):
            (real / "data" / n).parent.mkdir(parents=True, exist_ok=True)
            (real / "data" / n).write_text("{}")
        (real / "config.json").write_text(json.dumps({"simkl": {"client_id": "SECRET", "write_through": True}, "steam": {"api_key": "SECRET"}, "tmdb": {"api_key": "SECRET"}, "imdb": {"user_id": "SECRET"},
                                                      "profile": {"name": "Mira"}, "look": {"theme": "light"}, "updates": {"auto": True, "channel": "stable"}, "tell": {"on": True, "closed": True}}))
        before = sorted(str(p) for p in real.rglob("*"))
        local.copy_library(real, to)
        self.assertEqual(sorted(p.relative_to(to).as_posix() for p in to.rglob("*") if p.is_file()), ["config.json", "data/cache/img/a.jpg", "data/library.json", "data/sources/simkl.json", "data/tiers.json"])
        text = (to / "config.json").read_text(encoding="utf-8")
        self.assertNotIn("SECRET", text)
        self.assertEqual(json.loads(text), {"profile": {"name": "Mira", "welcomed": True}, "look": {"theme": "light"}, "updates": {"auto": False, "channel": "beta"}, "tell": {"on": False, "closed": False}})
        self.assertEqual(sorted(str(p) for p in real.rglob("*")), before)               # the real one is only read


if __name__ == "__main__":
    unittest.main()
