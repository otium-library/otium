"""Tier lists of your own: made, named, filled, put in order and deleted, without touching the library, a rating or a site."""
import json
import unittest
from unittest import mock

from test_app import FILM, SAFE, Clean

import actions as D  # noqa: E402
import catalog  # noqa: E402
import core  # noqa: E402
import sift  # noqa: E402
import tiers as T  # noqa: E402
import tracker  # noqa: E402

SONG = {**FILM, "key": "deezer-9", "medium": "music", "title": "A Slow Song", "creator": "Somebody", "ids": {"deezer": "9"}, "source": "Deezer"}
ON = ["movie", "tv", "anime", "game", "manga", "book", "music"]


@unittest.skipUnless(SAFE, "refuses to run on anything but a temporary folder")
class Tiers(Clean):
    def setUp(self):
        super().setUp()
        T.FILE.unlink(missing_ok=True)
        for d in (T.SEEN, T.GONE, T.MADE, sift.KEPT):
            d.clear()

    def do(self, **b):
        return T.act(b, D.library(), {"movie-1": FILM, "deezer-9": SONG}.get)

    def new(self, name="Christopher Nolan Movies"):
        return self.do(op="new", name=name)["id"]

    def rows(self, lid):
        return {r["title"]: [t["title"] for t in r["tiles"]] for r in T.page({"list": lid}, D.library())["rows"] if r["tiles"]}

    def seen(self, *titles, **more):
        self.site("simkl", *({"medium": "movie", "title": t, "year": 2001, "status": "completed", "ids": {"simkl": n}, **more} for n, t in enumerate(titles, 1)))
        return [next(i["id"] for i in D.library()["items"] if i["title"] == t) for t in titles]

    def test_made_named_deleted_and_brought_back(self):
        a = self.new("  Films   of 2024 ")
        self.assertEqual([x["name"] for x in T.overview({}, D.library())["lists"]], ["Films of 2024"])
        self.do(op="name", list=a, name="Best of 2024")
        ref, = self.seen("One")
        self.do(op="put", list=a, id=ref, tier="S")
        self.do(op="drop", list=a)
        self.assertEqual(T.overview({}, D.library())["lists"], [])
        self.assertTrue(self.do(op="put", list=a, id=ref, tier="S")["error"])
        self.do(op="undrop", list=a)
        self.assertEqual((T.overview({}, D.library())["lists"][0]["name"], self.rows(a)), ("Best of 2024", {"S": ["One"]}))

    def test_a_list_needs_a_name(self):
        self.assertTrue(self.do(op="new", name="   ")["error"])
        self.assertTrue(self.do(op="name", list=self.new(), name="")["error"])
        self.assertEqual(len(self.do(op="new", name="x" * 500)["id"]), 10)
        self.assertEqual(len(T.overview({}, D.library())["lists"][0]["name"]), T.LONG)

    def test_lists_know_nothing_of_each_other(self):
        ref, = self.seen("One")
        a, b = self.new("A"), self.new("B")
        self.do(op="put", list=a, id=ref, tier="S")
        self.do(op="put", list=b, id=ref, tier="F")
        self.assertEqual({x["name"]: x["row"] for x in T.overview({"id": ref}, D.library())["lists"]}, {"A": "S", "B": "F"})

    def test_order_within_and_between_rows(self):
        a, refs = self.new(), self.seen("One", "Two", "Three")
        for r in refs:
            self.do(op="put", list=a, id=r, tier="A")
        self.assertEqual(self.rows(a), {"A": ["One", "Two", "Three"]})
        self.do(op="put", list=a, id=refs[2], tier="A", n=0)
        self.assertEqual(self.rows(a), {"A": ["Three", "One", "Two"]})
        self.do(op="put", list=a, id=refs[2], tier="A", n=1)
        self.assertEqual(self.rows(a), {"A": ["One", "Three", "Two"]})
        self.do(op="put", list=a, id=refs[0], tier="S", n=99)
        self.assertEqual(self.rows(a), {"S": ["One"], "A": ["Three", "Two"]})
        self.do(op="put", list=a, id=refs[0], tier="")
        self.assertEqual(self.rows(a), {"A": ["Three", "Two"]})

    def test_a_place_is_always_found_between_two(self):
        a, refs = self.new(), self.seen("One", "Two", "Three")
        for r in refs:
            self.do(op="put", list=a, id=r, tier="A")
        for n in range(80):                                  # the two behind the first change places again and again
            last = self.rows(a)["A"][2]
            self.do(op="put", list=a, id=refs[["One", "Two", "Three"].index(last)], tier="A", n=1)
            self.assertEqual(self.rows(a)["A"][1], last, n)

    def test_moving_one_title_changes_that_one_alone(self):
        a, refs = self.new(), self.seen("One", "Two", "Three")
        for r in refs:
            self.do(op="put", list=a, id=r, tier="A")
        was = T.load()[a]["in"]
        self.do(op="put", list=a, id=refs[2], tier="A", n=1)
        now = T.load()[a]["in"]
        self.assertEqual([r for r in now if json.dumps(now[r]) != json.dumps(was[r])], [r for r in now if now[r]["card"]["title"] == "Three"])

    def test_a_title_you_do_not_have_stays_out_of_the_library(self):
        a, n = self.new(), len(D.library()["items"])
        self.assertTrue(self.do(op="put", list=a, key="movie-1", tier="S")["ok"])
        self.assertEqual((len(D.library()["items"]), self.rows(a)), (n, {"S": [FILM["title"]]}))
        t = T.page({"list": a}, D.library())["rows"][0]["tiles"][0]
        self.assertEqual((t["key"], t.get("mine")), ("movie-1", None))

    def test_the_same_title_from_the_library_and_from_a_catalogue_is_one(self):
        a = self.new()
        self.do(op="put", list=a, key="movie-1", tier="S")
        ref = D.do({"op": "add", "key": "movie-1"}, {"movie-1": FILM}.get)["id"]
        t = T.page({"list": a}, D.library())["rows"][0]["tiles"][0]
        self.assertEqual((t["id"], t["mine"]), (ref, True))
        self.do(op="put", list=a, id=ref, tier="B")
        self.assertEqual(self.rows(a), {"B": [FILM["title"]]})

    def test_rating_and_status_are_left_alone(self):
        a, (ref,) = self.new(), self.seen("One", rating=4)
        before = json.dumps(D.item(ref), sort_keys=True)
        self.do(op="put", list=a, id=ref, tier="S")
        self.assertEqual(json.dumps(D.item(ref), sort_keys=True), before)

    def test_what_makes_no_sense_changes_nothing(self):
        a = self.new()
        for b in ({"op": "put", "key": "movie-1", "tier": "Z"}, {"op": "put", "key": "nobody-1", "tier": "S"}, {"op": "put", "tier": "S"}, {"op": "put", "ref": "gone", "tier": "S"}, {"op": "dance"}):
            self.assertTrue(self.do(list=a, **b).get("error"), b)
        self.assertTrue(self.do(op="put", list="nowhere", key="movie-1", tier="S")["error"])
        self.assertEqual(self.rows(a), {})
        self.assertTrue(T.page({"list": "nowhere"}, D.library())["error"])

    def test_a_damaged_entry_costs_only_itself(self):
        a = self.new()
        self.do(op="put", list=a, key="movie-1", tier="S")
        d = core.load_json(T.FILE)
        d["lists"][a]["in"].update(x=None, y={"row": "S"}, z={"row": "Q", "pos": 1, "card": {"title": "t", "medium": "movie"}})
        d["lists"]["bad"] = 7
        core.save_json(T.FILE, d)
        self.assertEqual((self.rows(a), len(T.overview({}, D.library())["lists"])), ({"S": [FILM["title"]]}, 1))

    def test_it_is_backed_up(self):
        self.assertIn(T.FILE, [f for f, _ in core._kept().values()])

    def test_the_name_says_what_to_look_for(self):
        for name, q, kind in (("Christopher Nolan Movies", "Christopher Nolan", "movie"), ("My best games of all time", "", "game"), ("Ghibli films ranked", "Ghibli", "movie"), ("Films of 2024", "", "movie"), ("Pixar", "Pixar", "")):
            self.assertEqual(T.hint(name), {"q": q, "kind": kind}, name)

    def test_the_search_shows_where_things_stand(self):
        a, (one, _) = self.new(), self.seen("One Lamp", "Two Lamps")
        self.do(op="put", list=a, id=one, tier="C")
        with mock.patch.object(catalog, "search", return_value={"items": [{**FILM, "in": None}], "who": [], "more": False, "missing": []}):
            d = T.add_page({"list": a, "q": "lamp", "src": "all"}, D.library(), None, ON)
        self.assertEqual([r["title"] for r in d["rows"]], ["In your library", "Movies"])
        self.assertEqual({t["title"]: t.get("tier") for t in d["rows"][0]["tiles"]}, {"One Lamp": "C", "Two Lamps": None})
        self.assertTrue(self.do(op="put", list=a, key=FILM["key"], tier="S")["ok"], "what was shown can be placed")
        d = T.add_page({"list": a}, D.library(), None, ON)
        self.assertEqual((len(d["rows"][0]["tiles"]), d["count"]), (2, 2))
        self.assertTrue(T.add_page({"list": a, "kind": "movie"}, D.library(), None, ON)["groups"], "one kind has its filters")

    def test_a_person_brings_their_films(self):
        a = self.new()
        with mock.patch.object(T, "_human", return_value=("Jane Doe", [{**FILM, "year": 1999}, {**FILM, "key": "movie-2", "title": "Later", "ids": {}, "year": 2020}])) as asked:
            for _ in range(2):
                d = T.add_page({"list": a, "q": "jane doe", "by": "1", "src": "all"}, D.library(), None, ON)
            self.assertEqual(asked.call_count, 1)
        self.assertEqual((d["rows"][0]["title"], [t["title"] for t in d["rows"][0]["tiles"]]), ("By Jane Doe", ["Later", FILM["title"]]))

    # ---- unranked

    def test_unranked_is_a_row_below_the_others(self):
        a, refs = self.new(), self.seen("One", "Two")
        self.do(op="put", list=a, id=refs[0], tier="U")
        self.do(op="put", list=a, id=refs[1], tier="B")
        self.assertEqual([r["title"] for r in T.page({"list": a}, D.library())["rows"]], ["S", "A", "B", "C", "D", "F", "U"])
        d = T.overview({}, D.library())["lists"][0]
        self.assertEqual((self.rows(a), d["count"], d["left"]), ({"U": ["One"], "B": ["Two"]}, 2, 1))
        self.do(op="put", list=a, id=refs[0], tier="S")
        self.assertEqual((self.rows(a), T.page({"list": a}, D.library())["left"]), ({"S": ["One"], "B": ["Two"]}, 0))

    def test_many_are_collected_at_once_and_taken_back(self):
        a, refs = self.new(), self.seen("One", "Two", "Three")
        self.do(op="put", list=a, id=refs[0], tier="S")
        T.SEEN["movie-1"] = FILM
        keys = [*refs, "movie-1", "nobody-1"]
        self.assertTrue(self.do(op="collect", list=a, keys=keys)["ok"])
        self.assertEqual(self.rows(a), {"S": ["One"], "U": ["Two", "Three", FILM["title"]]}, "what stood somewhere stays there")
        self.do(op="put", list=a, id=refs[1], tier="A")
        self.do(op="uncollect", list=a, keys=keys[1:])
        self.assertEqual(self.rows(a), {"S": ["One"], "A": ["Two"]}, "what was ranked since then stays")

    # ---- filters

    CARDS = [{**FILM, "key": f"m-{n}", "title": t, "year": y, "genres": g, "score": s, "votes": 900, "ids": {}, "source": "Simkl", "poster": "https://image.tmdb.org/t/p/w500/a.jpg"} for n, (t, y, g, s) in enumerate((("Old Crime", 1974, ["Crime", "Drama"], 9.1), ("New Crime", 2014, ["Crime", "Thriller"], 7.2), ("New Drama", 2016, ["Drama"], 8.4)))]

    def test_hundreds_go_in_with_one_press(self):
        lid, names = self.new(), [f"Film Number {n}" for n in range(1, 1201)]
        for n, t in enumerate(names):
            T.SEEN[f"k{n}"] = {**FILM, "key": f"k{n}", "title": t, "ids": {"tmdb": str(9000 + n)}}
        T.SEEN["again"] = {**FILM, "key": "again", "title": names[0], "ids": {"imdb": "tt9"}}
        keys = [*(f"k{n}" for n in range(1200)), "again"]
        self.do(op="collect", list=lid, keys=keys)
        self.assertEqual(self.rows(lid)["U"], names, "all of them, in the order they stood, and the same film from two catalogues once")
        self.do(op="uncollect", list=lid, keys=keys)
        self.assertEqual(self.rows(lid), {})

    def ask(self, lid, **q):
        return T.add_page({"list": lid, "src": "all", **q}, D.library(), None, ON)

    def names(self, d):
        return [t["title"] for r in d["rows"] for t in r["tiles"]]

    def test_years_are_read_in_every_way(self):
        for text, want in (("1990-1999", (1990, 1999)), ("2010-", (2010, None)), ("-1980", (None, 1980)), ("2024", (2024, 2024)), ("1999-1990", (1990, 1999)), ("", (None, None)), ("x", (None, None)), ("-", (None, None))):
            self.assertEqual(sift.years(text), want, text)

    def test_filters_of_a_person_and_a_search(self):
        a = self.new()
        with mock.patch.object(sift, "on_wikidata", return_value=self.CARDS):
            who = {"who": "wd:Q1", "who_name": "Jane Doe"}
            self.assertEqual(self.names(self.ask(a, **who)), ["New Drama", "New Crime", "Old Crime"])
            self.assertEqual(self.names(self.ask(a, sort="old", **who)), ["Old Crime", "New Crime", "New Drama"])
            for q, want in (({"genre": "Crime"}, ["New Crime", "Old Crime"]), ({"genre": "Crime|Drama"}, ["Old Crime"]), ({"years": "2010-"}, ["New Drama", "New Crime"]), ({"score": "8"}, ["New Drama", "Old Crime"]), ({"q": "crime", "years": "1970-1979"}, ["Old Crime"]), ({"kind": "tv"}, [])):
                self.assertEqual(self.names(self.ask(a, **who, **q)), want, q)
            self.assertEqual(self.ask(a, **who)["rows"][0]["title"], "Jane Doe")
        with mock.patch.object(catalog, "search", return_value={"items": [dict(c) for c in self.CARDS], "who": [], "more": False, "missing": []}):
            self.assertEqual(self.names(self.ask(a, q="new", genre="Drama")), ["New Drama", "Old Crime"])

    def test_a_director_and_an_actor_together(self):
        a, (one, two, three) = self.new(), self.CARDS
        with mock.patch.object(sift, "on_wikidata", side_effect=lambda qid, claims, *_: [one, two] if qid == "Q1" else [two, three]):
            self.assertEqual(self.names(self.ask(a, who="wd:Q1", cast="wd:Q2")), ["New Crime"])

    def test_filters_of_your_own_titles(self):
        a = self.new()
        self.seen("One", "Two", genres=["Drama"], rating=9)
        q = {"list": a, "src": "mine", "kind": "movie"}
        ask = lambda **m: self.names(T.add_page({**q, **m}, D.library(), None, ON))  # noqa: E731
        self.assertEqual((sorted(ask(genre="Drama", rated="9")), ask(rated="10"), ask(rated="none"), ask(years="1990-1999"), ask(status="planned")), (["One", "Two"], [], [], [], []))
        with mock.patch.object(sift, "on_wikidata", return_value=[{**self.CARDS[0], "key": "m-9", "title": "Two", "year": 2001}, self.CARDS[0]]):
            self.assertEqual(ask(who="wd:Q1"), ["Two"], "only what is in the library")

    def test_the_catalogue_is_asked_with_the_filters(self):
        a = self.new()
        with mock.patch.object(catalog, "browse", side_effect=lambda *x: ([dict(c) for c in self.CARDS] if x[4] == 1 else [], x[4] < 3)) as asked:
            d = self.ask(a, kind="movie", genre="Crime", years="1970-1979", score="9")
        self.assertEqual(asked.call_args_list[0].args[7], {"genres": ["Crime"], "from": 1970, "to": 1979, "score": 9})
        self.assertEqual((self.names(d), d["page"], d["next"], d["narrow"]), (["Old Crime"], 3, False, True), "it reads on until there is enough")

    def test_tmdb_gets_every_filter(self):
        with mock.patch.object(catalog.W, "tmdb_get", return_value={"results": [], "total_pages": 1}) as asked:
            catalog.browse("movie", "Crime", "popular", None, 1, "key", "ko", {"genres": ["Crime", "Drama"], "from": 1990, "to": 1999, "score": 8, "long": "90-120"})
        q = asked.call_args.kwargs
        self.assertEqual((q["with_genres"], q["primary_release_date.gte"], q["primary_release_date.lte"], q["vote_average__gte"], q["with_runtime__gte"], q["with_runtime__lte"], q["with_original_language"]), ("80,18", "1990-01-01", "1999-12-31", 8, "90", "120", "ko"))

    def test_only_what_works_is_offered(self):
        def got(kind, mine, typed=False, q={}, key=None):  # noqa: B006
            return sift.offered(kind, mine, typed, q, key)
        self.assertIn("long", got("movie", False, key="k"))
        self.assertNotIn("long", got("movie", False))
        self.assertNotIn("long", got("movie", False, q={"who": "tmdb:1"}, key="k"))
        self.assertEqual(got("music", False), ["who", "genre"])
        self.assertIn("rated", got("book", True))
        self.assertNotIn("sort", got("movie", False, typed=True))

    def test_nonsense_in_a_filter_is_left_out(self):
        a = self.new()
        self.assertEqual(sift.works("file:../x", "who", None), [])
        self.assertEqual(sift.works("ol:OL1A OR x", "who", None), [])
        d = T.add_page({"list": a, "src": "mine", "kind": "movie", "years": "abc", "score": "x", "sort": "nope", "page": "1"}, D.library(), None, ON)
        self.assertNotIn("error", d)

    def test_wikipedia_says_the_genre_in_its_first_sentence(self):
        c = {"source": "Wikipedia", "overview": "Inception is a 2010 science fiction heist film written by a man who likes horror. It is a comedy."}
        self.assertEqual(sift.genres_of(c), ["Sci-Fi"])

    def test_a_certificate_that_cannot_be_read_does_not_stop_otium(self):
        with mock.patch.object(core, "_CHECKS", []), mock.patch.object(core.ssl, "cert_time_to_seconds", side_effect=ValueError("odd date")), mock.patch.object(core.sys, "platform", "win32"):
            c = core.secure()
        self.assertEqual((c.verify_mode, c.check_hostname), (core.ssl.CERT_REQUIRED, True), "and nothing is checked less")

    def test_the_window_can_ask(self):
        for path in ("/api/tiers", "/api/tier", "/api/tieradd", "/api/tierwho"):
            self.assertIn(path, tracker.READ)
        self.assertEqual(tracker.READ["/api/tiers"]({}), {"lists": []})
        self.assertIn("/api/tiers", tracker.WRITE)


if __name__ == "__main__":
    unittest.main()
