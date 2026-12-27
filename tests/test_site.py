"""The website of Otium: everything it shows is really there, and nothing on it comes from or tells somebody else."""
import json
import re
import unittest
from html.parser import HTMLParser
from pathlib import Path

AT = Path(__file__).resolve().parent.parent / "service"


class Page(HTMLParser):
    def __init__(self, name):
        super().__init__()
        self.tags, self.ids = [], set()
        self.text = (AT / name).read_text(encoding="utf-8")
        self.feed(self.text)

    def handle_starttag(self, tag, attrs):
        self.tags.append((tag, dict(attrs)))
        if dict(attrs).get("id"):
            self.ids.add(dict(attrs)["id"])


class Site(unittest.TestCase):
    PAGES = ("index.html", "rules.html")

    def test_what_a_page_loads_is_in_the_folder(self):
        for name in self.PAGES:
            for tag, a in Page(name).tags:
                for one in [a.get("src") if tag != "a" else None, a.get("href") if tag == "link" and a.get("rel") != "canonical" else None, *[x.split()[0] for x in (a.get("srcset") or "").split(",") if x.strip()]]:
                    if one:
                        one = one.split("?")[0]
                        self.assertTrue(one.startswith("/look/") and (AT / one[1:]).is_file(), f"{name}: {one}")
        for css in (AT / "look").glob("*.css"):
            for one in re.findall(r"url\(([^)]+)\)", css.read_text(encoding="utf-8")):
                self.assertTrue((css.parent / one).is_file(), one)

    def test_nothing_from_elsewhere(self):
        for name in self.PAGES:
            p = Page(name)
            self.assertTrue(all(a.get("type") == "application/ld+json" or a.get("src", "").startswith("/look/") for t, a in p.tags if t == "script"))
            self.assertFalse([a for _, a in p.tags if any(k.startswith("on") or k == "style" for k in a)])         # the headers refuse them as well

    def test_the_script_keeps_to_itself(self):
        for f in (AT / "look").glob("*.js"):
            text = f.read_text(encoding="utf-8")
            for word in ("http:", "https:", "fetch(", "XMLHttpRequest", "sendBeacon", "localStorage", "cookie", "eval("):
                self.assertNotIn(word, text, f.name)

    def test_the_pieces_are_there_before_the_script(self):
        """`python tests/site.py` writes them; without it the page would be empty until the script has run."""
        p = Page("index.html")
        self.assertEqual(p.text.count("data-play="), p.text.count("<!--in--><"))
        self.assertGreater(sum(t == "button" for t, _ in p.tags), 100)

    def test_links_lead_somewhere(self):
        for name in self.PAGES:
            p = Page(name)
            for a in (a["href"] for t, a in p.tags if t == "a"):
                self.assertTrue(a in ("/", "/rules") or a[0] == "#" and a[1:] in p.ids or a.startswith(("https://github.com/otium-library/otium", "https://apps.microsoft.com/detail/9P35J2MG8DQH", "https://www.tvmaze.com")), a)

    def test_everything_to_press_has_a_name(self):
        for name, words in re.findall(r"<button([^>]*)>(.*?)</button>", Page("index.html").text, re.S):
            self.assertTrue("aria-label=" in name or re.sub(r"<[^>]+>", "", words).strip(), name)

    def test_the_facts_for_search_engines(self):
        d = json.loads(re.search(r'ld\+json">(.*?)</script>', Page("index.html").text, re.S)[1])
        self.assertEqual((d["name"], d["offers"]["price"]), ("Otium", "0"))
        rules = json.loads((AT / "vercel.json").read_text(encoding="utf-8"))
        self.assertEqual({h["source"] for h in rules["headers"]}, {"/", "/rules", r"/look/(.*)\.(webp|jpg|svg|woff2|ttf)"})


if __name__ == "__main__":
    unittest.main()
