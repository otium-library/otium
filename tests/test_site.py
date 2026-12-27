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
                        self.assertTrue(one.startswith("/look/") and (AT / one[1:]).is_file(), f"{name}: {one}")
        for css in (AT / "look").glob("*.css"):
            for one in re.findall(r"url\(([^)]+)\)", css.read_text(encoding="utf-8")):
                self.assertTrue((css.parent / one).is_file(), one)

    def test_no_scripts(self):
        for name in self.PAGES:
            p = Page(name)
            self.assertTrue(all(a.get("type") == "application/ld+json" for t, a in p.tags if t == "script"))
            self.assertFalse([a for _, a in p.tags if any(k.startswith("on") or k == "style" for k in a)])         # the headers refuse them as well

    def test_links_lead_somewhere(self):
        for name in self.PAGES:
            p = Page(name)
            for a in (a["href"] for t, a in p.tags if t == "a"):
                self.assertTrue(a in ("/", "/rules") or a[0] == "#" and a[1:] in p.ids or a.startswith(("https://github.com/otium-library/otium", "https://apps.microsoft.com/detail/9P35J2MG8DQH")), a)

    def test_pictures_say_what_they_show(self):
        for t, a in Page("index.html").tags:
            if t == "img":
                self.assertTrue(len(a["alt"]) > 20 and a["width"] and a["height"], a)

    def test_the_facts_for_search_engines(self):
        d = json.loads(re.search(r'ld\+json">(.*?)</script>', Page("index.html").text, re.S)[1])
        self.assertEqual((d["name"], d["offers"]["price"]), ("Otium", "0"))
        rules = json.loads((AT / "vercel.json").read_text(encoding="utf-8"))
        self.assertEqual({h["source"] for h in rules["headers"]}, {"/", "/rules", "/look/(.*)"})


if __name__ == "__main__":
    unittest.main()
