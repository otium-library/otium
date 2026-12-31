"""Your sites on one page: what each lacks, sending all of it with one click, and leaving a site out for one title."""
import tempfile
import time
import unittest
from pathlib import Path
from unittest import mock

from test_app import SAFE, Clean

import accounts as A  # noqa: E402
import actions as D  # noqa: E402
import core  # noqa: E402
import outbox as O  # noqa: E402
import sites as S  # noqa: E402


class Now:
    """A thread that does its work at once."""
    def __init__(self, target, daemon=True):
        self.start = target


@unittest.skipUnless(SAFE, "refuses to run on anything but a temporary folder")
class Sites(Clean):
    def setUp(self):
        super().setUp()
        self.went = []
        kinds = {s: k for s, (_, k) in A.SENDERS.items()}
        for p in (mock.patch.object(A, "signed_in", lambda s: s in ("simkl", "anilist")), mock.patch.object(A, "by_click", lambda s: s in A.SENDERS), mock.patch.object(S.time, "sleep"), mock.patch.object(S.threading, "Thread", Now), mock.patch.object(O, "_newest", lambda s: 0.0),
                  mock.patch.dict(A.SENDERS, {s: (lambda it, s=s: self.went.append((s, it["title"], A.stars(it, s))) or {"ok": True}, kinds[s]) for s in kinds})):
            p.start()
            self.addCleanup(p.stop)
        S.ENDED.clear()

    def card(self, key):
        return next(c for c in S.page()["sites"] if c["key"] == key)

    def anime(self, site, rating=None, n=5):
        self.site(site, {"medium": "anime", "title": f"Story {n}", "year": 2020, "status": "completed", "rating": rating, "ids": {"mal": str(n), "anilist": str(n)}})

    def test_what_a_site_lacks_goes_there_with_one_click_and_only_once(self):
        self.anime("mal", 8.0)
        self.assertEqual((self.card("anilist")["todo"], self.card("anilist")["do"]), (1, "Sync 1"))
        self.assertEqual(self.went, [])                                         # looking at the page sends nothing
        S.act({"op": "send", "service": "anilist"}, None)
        self.assertEqual(self.went, [("anilist", "Story 5", 8.0)])              # with the rating from the other site, as AniList has none
        self.assertEqual((self.card("anilist")["todo"], self.card("anilist")["short"]), (0, "1 title sent"))
        S.act({"op": "send", "service": "anilist"}, None)
        self.assertEqual(len(self.went), 1)

    def test_a_site_that_is_left_out_for_a_title_stays_left_out(self):
        self.anime("mal", 8.0)
        ref = next(i["id"] for i in core.load_json(core.LIBRARY)["items"])
        A.set_sending("anilist", True)
        A.choose(ref, "anilist", False)
        self.assertEqual((A.spread(ref), self.card("anilist")["todo"]), ([], 0))
        spot = next(p for p in A.places(D.item(ref)) if p["key"] == "anilist")
        self.assertEqual((spot.get("on"), spot["how"], spot["state"]), (None, "send", "off"))
        A.choose(ref, "anilist", True)
        self.assertEqual(self.went[-1][0], "anilist")

    def test_one_title_can_go_to_a_site_that_is_switched_off(self):
        self.anime("mal", 8.0)
        ref = next(i["id"] for i in core.load_json(core.LIBRARY)["items"])
        with mock.patch.object(A.threading, "Thread", Now):
            A.choose(ref, "anilist", True)
            D.do({"op": "set", "id": ref, "rating": 6}, None, A.spread)         # and so do later changes to this title
        self.assertEqual([w for w in self.went if w[0] == "anilist"], [("anilist", "Story 5", 8.0), ("anilist", "Story 5", 6.0)])
        self.assertFalse(A.sends("anilist"))                                    # nothing else does
        A.choose(ref, "mal", True)                                              # not signed in there: it waits for that
        self.assertEqual((A.notes(ref)["mal"]["state"], [w for w in self.went if w[0] == "mal"]), ("signin", []))

    def test_a_rating_changed_over_there_is_not_changed_back(self):
        self.anime("anilist", 9.0)
        ref = next(i["id"] for i in core.load_json(core.LIBRARY)["items"])
        D.do({"op": "set", "id": ref, "rating": 5}, None)
        lib = core.load_json(core.LIBRARY)
        for s in lib["sources"]:
            s["retrieved"] = "2099-01-01T00:00:00+00:00"                        # their list was read after you rated here
        self.assertEqual(O.lacking(lib, "anilist"), [])
        for s in lib["sources"]:
            s["retrieved"] = "2001-01-01T00:00:00+00:00"
        self.assertEqual([d for _, d in O.lacking(lib, "anilist")], ["Change your 9 to 5"])

    def test_the_one_switch_covers_sites_you_sign_in_to_later(self):
        S.act({"op": "keep", "on": True}, None)
        self.assertEqual([s for s in A.SENDERS if A.sends(s)], ["simkl", "anilist"])
        with mock.patch.object(A, "signed_in", lambda s: True):
            self.assertFalse(A.sends("mal"))
            A.in_step("mal")
            self.assertTrue(A.sends("mal"))
            S.act({"op": "keep", "on": False}, None)
            self.assertEqual([s for s in A.SENDERS if A.sends(s)], [])
            A.in_step("mal")
            self.assertFalse(A.sends("mal"))

    def test_syncing_reads_first_and_sends_only_where_you_switched_it_on(self):
        self.anime("mal", 8.0)
        order = []
        A.set_sending("simkl", True)
        S.act({"op": "sync"}, lambda then: (order.append("read"), then()))
        self.assertEqual((order, {w[0] for w in self.went}), (["read"], {"simkl"}))

    def test_syncing_also_sends_where_you_just_said_yes_but_never_where_you_are_not_signed_in(self):
        self.anime("simkl", 8.0)
        S.act({"op": "sync", "keys": ["anilist", "mal"]}, lambda then: then())
        self.assertEqual(({w[0] for w in self.went}, A.sends("anilist")), ({"anilist"}, False))     # this once: the switch stays as it was

    def test_what_you_rate_before_signing_in_goes_there_once_you_have(self):
        self.anime("mal", 8.0)
        self.site("mal", {"medium": "anime", "title": "Story 6", "year": 2020, "status": "completed", "rating": None, "ids": {"mal": "6"}})
        ref = next(i["id"] for i in core.load_json(core.LIBRARY)["items"])
        spot = lambda: next(p for p in A.places(D.item(ref)) if p["key"] == "mal")
        self.assertEqual((spot()["how"], self.card("mal")["short"] == "Not signed in"), ("signin", False))
        S.act({"op": "keep", "on": True}, None)
        self.assertEqual((self.card("mal")["act"], self.card("mal")["do"]), ("signin", "Sign in"))      # it says so instead of a tick
        with mock.patch.object(A.threading, "Thread", Now):
            D.do({"op": "set", "id": ref, "rating": 6}, None, A.spread)
            self.assertEqual([w for w in self.went if w[0] == "mal"], [])
            with mock.patch.object(A, "signed_in", lambda s: True):
                A.arrived("mal")
                self.assertEqual(([w[2] for w in self.went if w[0] == "mal"], A.sends("mal"), spot()["state"]), ([6.0], True, "there"))
                A.arrived("mal")
                self.assertEqual(len([w for w in self.went if w[0] == "mal"]), 1)                       # once

    def test_one_title_chosen_before_signing_in_goes_there_without_switching_the_site_on(self):
        self.anime("mal", 8.0)
        ref = next(i["id"] for i in core.load_json(core.LIBRARY)["items"])
        A.choose(ref, "mal", True)
        with mock.patch.object(A, "signed_in", lambda s: True), mock.patch.object(A.threading, "Thread", Now):
            A.arrived("mal")
            self.assertEqual(([w[0] for w in self.went], A.sends("mal")), (["mal"], False))

    def test_signing_in_to_simkl_counts_for_the_one_switch_too(self):
        S.act({"op": "keep", "on": True}, None)
        A._config(lambda c: c["simkl"].update(write_through=""))
        answers = [{"device_code": "d", "user_code": "ABCD", "interval": 0}, {"access_token": "made up"}]
        began = []
        with mock.patch.object(A.C, "_simkl_post", lambda *a: answers.pop(0)), mock.patch.object(A.C, "_save_simkl"), mock.patch.object(A.C, "simkl_cid", lambda: "x"), mock.patch.object(A.threading, "Thread", Now):
            A.connect("simkl", "", began.append)
        self.assertEqual((began, A.sends("simkl")), (["simkl"], True))

    def test_a_site_out_of_reach_ends_the_round(self):
        for n in (5, 6):
            self.anime("mal" if n == 5 else "simkl", 8.0, n)
        with mock.patch.dict(A.SENDERS, {"anilist": (lambda it: self.went.append(it["title"]) or {"ok": False, "why": "timed out"}, A.SENDERS["anilist"][1])}):
            S.act({"op": "send", "service": "anilist"}, None)
        self.assertEqual((len(self.went), self.card("anilist")["short"] != "1 title sent"), (1, True))


class Shared(unittest.TestCase):
    def test_a_file_is_read_once_until_it_changes(self):
        p = Path(tempfile.mkdtemp()) / "x.json"
        core.save_json(p, {"n": 1})
        a = core.shared(p)
        self.assertIs(core.shared(p), a)
        time.sleep(0.01)
        core.save_json(p, {"n": 2})
        self.assertEqual(core.shared(p), {"n": 2})
        p.unlink()
        self.assertEqual(core.shared(p, "gone"), "gone")


if __name__ == "__main__":
    unittest.main()
