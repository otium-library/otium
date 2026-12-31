"""What belongs to one year: worked out from notes and dates, with nothing made up, and the same on two PCs."""
import json
import unittest
from datetime import date, timedelta

from test_app import SAFE, Clean

import actions as D  # noqa: E402
import cloud  # noqa: E402
import core  # noqa: E402
import notices  # noqa: E402
import yearbook as Y  # noqa: E402


def lib(*items, sources=("steam", "simkl")):
    """Made-up titles in the shape the library gives them."""
    out = []
    for i, it in enumerate(items):
        it = {"title": f"Title {i}", "medium": "movie", "status": "completed", "source": "simkl", "ids": {"simkl": it.get("n", i + 1)}, **it}
        one = core.combine([core.make_item(it.pop("source"), **{k: v for k, v in it.items() if k != "n"})])
        one["rating"] = core.my_rating(one)
        out.append(one)
    return {"items": out, "sources": [{"name": s, "count": 1} for s in sources]}


def game(h, n=1, **more):
    return {"medium": "game", "status": "unknown", "source": "steam", "title": f"Game {n}", "ids": {"steam": n}, "extra": {"playtime_hours": h}, **more}


NEW = date(2027, 1, 1)


@unittest.skipUnless(SAFE, "refuses to run on anything but a temporary folder")
class Years(Clean):
    def setUp(self):
        super().setUp()
        Y.FILE.unlink(missing_ok=True)

    def at(self, day, *items, **more):
        Y.note(lib(*items, **more), today=day)

    def test_hours_of_a_year_are_what_was_added_in_it(self):
        self.at(NEW, game(120))
        self.at(date(2027, 3, 4), game(125.5))
        self.at(date(2027, 12, 30), game(140))
        self.at(date(2028, 2, 1), game(150))
        now = lib(game(150))
        self.assertEqual(20, sum(Y.gather(now, 2027, date(2028, 2, 2))["hours"].values()))
        self.assertEqual(10, sum(Y.gather(now, 2028, date(2028, 2, 2))["hours"].values()))
        self.assertEqual({}, Y.gather(now, 2026, date(2028, 2, 2))["hours"])
        self.assertEqual(5.5, Y.gather(now, 2027, date(2028, 2, 2))["months"][2]["hours"])

    def test_a_total_that_goes_back_and_forth_is_not_counted_twice(self):
        self.at(NEW, game(100))
        for d, h in ((2, 90), (3, 100), (4, 90), (5, 101)):
            self.at(date(2027, 1, d), game(h))
        self.assertEqual(1, sum(Y.gather(lib(game(101)), 2027, NEW + timedelta(9))["hours"].values()))

    def test_a_tool_on_steam_is_no_game(self):
        self.at(NEW, game(100, title="Wallpaper Engine"))
        self.at(date(2027, 1, 3), game(160, title="Wallpaper Engine"))
        self.assertEqual({}, Y.gather(lib(game(160, title="Wallpaper Engine")), 2027, date(2027, 2, 1))["hours"])

    def test_a_new_game_starts_at_nothing_and_a_new_site_does_not(self):
        self.at(NEW, game(100), sources=("steam",))
        self.at(date(2027, 2, 1), game(100), game(8, 2), sources=("steam",))
        old = game(300, 3, source="epic", ids={"epic": "x"})
        self.at(date(2027, 2, 2), game(100), game(8, 2), old, sources=("steam", "epic"))
        got = Y.gather(lib(game(100), game(8, 2), old), 2027, date(2027, 3, 1))["hours"]
        self.assertEqual([8], list(got.values()))

    def test_finished_without_a_date_counts_from_the_day_it_was_seen(self):
        plan, seen = {"title": "Late", "medium": "anime", "status": "planned"}, {"title": "Late", "medium": "anime"}
        was = {"title": "Long ago", "medium": "anime", "n": 9, "ids": {"simkl": 9}}
        self.at(NEW, plan, was)
        self.at(date(2027, 5, 6), seen, was)
        real = Y.gather(lib(seen, was), 2027, date(2027, 6, 1))["real"]
        self.assertEqual({"2027-05-06": ["Late"]}, {d: [i["title"] for i in v] for d, v in real.items()})

    def test_another_id_later_is_still_the_same_title(self):
        self.at(NEW, game(100))
        more = game(101, ids={"steam": 1, "imdb": "tt1"})
        self.at(date(2027, 2, 1), more)
        self.assertEqual(1, len(Y.load()["in"]))
        self.assertEqual(1, sum(Y.gather(lib(more), 2027, date(2027, 3, 1))["hours"].values()))

    def test_a_list_brought_in_waits_for_an_answer(self):
        many = [{"title": f"Film {n}", "ids": {"simkl": n}, "dates": {"finished": "2026-06-19"}} for n in range(1, 31)]
        one = {"title": "Real", "ids": {"simkl": 99}, "dates": {"finished": "2026-12-23"}}
        all_ = lib(*many, one)
        p = Y.page(all_, 2026, NEW)
        self.assertEqual([("Film", 1)], [(x["label"], x["n"]) for x in p["figures"]])
        self.assertEqual([(30, False, "30 films")], [(x["n"], x["asked"], x["note"]) for x in p["lists"]])
        self.assertEqual(1, Y.count(all_["items"], 2026)["movie"])
        Y.act({"op": "say", "id": "2026-06-19", "on": True}, all_)
        p = Y.page(all_, 2026, NEW)
        self.assertEqual(31, p["figures"][0]["n"])
        self.assertEqual(0, p["months"][5]["n"], "the year may be right, the day is not")
        Y.act({"op": "say", "id": "2026-06-19", "on": False}, all_)
        self.assertEqual((1, True), (Y.page(all_, 2026, NEW)["figures"][0]["n"], Y.page(all_, 2026, NEW)["lists"][0]["asked"]))

    def test_a_long_day_of_films_is_a_list_and_a_good_evening_is_not(self):
        day = lambda n, mins: lib(*({"title": f"F{x}", "ids": {"simkl": x}, "dates": {"finished": "2026-02-02"}, "extra": {"runtime_min": mins}} for x in range(1, n + 1)))      # noqa: E731
        self.assertEqual(1, len(Y.page(day(7, 200), 2026, NEW)["lists"]))
        self.assertEqual(0, len(Y.page(day(4, 120), 2026, NEW)["lists"]))

    def test_a_whole_series_ticked_off_at_once_is_no_binge(self):
        show = lambda n, s="in_progress": {"title": "Long", "medium": "tv", "status": s, "progress": {"done": n, "total": 200, "unit": "episodes"}}      # noqa: E731
        self.at(NEW, show(1))
        self.at(date(2027, 1, 5), show(13))
        self.at(date(2027, 1, 9), show(200, "completed"))
        f = Y.gather(lib(show(200, "completed")), 2027, date(2027, 2, 1))
        self.assertEqual(([12], 1), (list(f["episodes"].values()), len(f["done"])))

    def story(self):
        films = [{"title": f"Film {n}", "ids": {"simkl": n}, "rating": 6 + n % 4, "genres": ["Drama"], "dates": {"finished": f"2027-{n:02d}-1{n % 9}"},
                  "extra": {"runtime_min": 120, "tmdb_score": 5}} for n in range(1, 13)]
        self.at(NEW, game(10))
        self.at(date(2027, 8, 1), game(60))
        return lib(*films, game(60))

    def test_the_pages_tell_only_what_there_is(self):
        p = Y.page(self.story(), 2027, date(2028, 1, 2))
        kinds = [s["kind"] for s in p["slides"]]
        self.assertEqual(["cover", "wall", "pair", "months", "best", "odd", "bars", "play", "end"], kinds)
        self.assertEqual("12 films", p["slides"][1]["big"])
        self.assertIn("All of them in Game 1", p["slides"][7]["line"])
        self.assertNotIn("None", json.dumps(p["slides"]))
        self.assertEqual([], Y.page(lib(), 2027, date(2027, 1, 1))["slides"])

    def test_the_first_day_of_a_year_with_an_empty_library(self):
        p = Y.page(lib(), None, NEW)
        self.assertEqual((2027, True, [], []), (p["year"], p["now"], p["figures"], p["rows"]))

    def test_january_looks_back_until_there_is_something_new(self):
        old = [{"dates": {"finished": f"2026-0{i}-03"}} for i in range(1, 8)]
        self.assertEqual([2026, 2026], [Y.page(lib(*old), None, d)["year"] for d in (NEW, date(2027, 1, 31))])
        self.assertEqual([2027, 2027], [Y.page(lib(*old), y, d)["year"] for y, d in ((None, date(2027, 2, 1)), (2027, NEW))])
        self.assertEqual(2027, Y.page(lib(*old, {"dates": {"finished": "2027-01-01"}}), None, NEW)["year"])

    def test_two_pcs_come_to_the_same_year(self):
        self.at(NEW, game(100))
        self.at(date(2027, 2, 1), game(110))
        here = {k: v for k, v, _ in Y.entries()}
        Y.FILE.unlink()
        self.at(date(2027, 1, 20), game(104), {"title": "Old", "medium": "movie"})
        self.at(date(2027, 3, 1), game(130), {"title": "Old", "medium": "movie"})
        Y.take({**here, **{k: v for k, v, _ in Y.entries()}})
        f = Y.gather(lib(game(130), {"title": "Old", "medium": "movie"}), 2027, date(2027, 4, 1))
        self.assertEqual((30, []), (sum(f["hours"].values()), f["done"]))

    def test_it_travels_with_online_sync(self):
        self.at(NEW, game(100))
        Y.act({"op": "say", "id": "2026-06-19", "on": True}, None)
        was, now = Y.load(), cloud.flat()
        mine = {k: v for k, v in now.items() if k[0] == "y"}
        self.assertEqual(3, len(mine))
        Y.FILE.unlink()
        cloud.write({k: {"t": 1, "v": v} for k, (v, _) in now.items()}, cloud.flat())
        self.assertEqual((was["in"], was["say"]), (Y.load()["in"], Y.load()["say"]))
        Y.take({("a", "h", "nonsense"): 4, ("a", "h", "2027-01-01"): "x", ("a", "q", "2027-01-01"): 1})
        self.assertEqual({}, Y.load()["in"])

    def test_building_the_library_writes_it_down(self):
        self.site("steam", {"medium": "game", "title": "Game", "status": "unknown", "ids": {"steam": 5}, "extra": {"playtime_hours": 7}})
        D.library()
        core.build_library()
        self.assertEqual([[7.0]], [list(e["h"].values()) for e in Y.load()["in"].values()])

    def test_the_message_at_new_year_leaves_lists_out(self):
        many = [{"title": f"Film {n}", "ids": {"simkl": n}, "dates": {"finished": "2026-06-19"}} for n in range(1, 31)]
        real = [{"title": f"Real {n}", "ids": {"simkl": 100 + n}, "dates": {"finished": f"2026-0{n}-02"}} for n in range(1, 7)]
        self.assertEqual([], list(notices.year(lib(*many)["items"], NEW)))
        said = list(notices.year(lib(*many, *real)["items"], NEW))
        self.assertEqual(("Your 2026", "year:2026"), (said[0]["title"], said[0]["go"]))
        self.assertIn("6 films", said[0]["text"])


if __name__ == "__main__":
    unittest.main()
