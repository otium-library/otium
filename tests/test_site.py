"""The website of Otium: everything it shows is really there, and nothing on it comes from or tells somebody else."""
import json
import re
import shutil
import subprocess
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
    PAGES = ("index.html", "rules.html", "download.html", "guides/films.html", "guides/anime.html", "guides/games.html")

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
        ids = {"/": Page("index.html").ids, "/download": Page("download.html").ids}
        for name in self.PAGES:
            p = Page(name)
            for a in (a["href"] for t, a in p.tags if t == "a"):
                page, _, part = a.partition("#")
                self.assertTrue(a in ("/rules", "/get", "/get/beta", "/guides/films", "/guides/anime", "/guides/games") or page in ids and (not part or part in ids[page]) or a[0] == "#" and a[1:] in p.ids or a.startswith(("https://github.com/otium-library/otium", "https://apps.microsoft.com/detail/9P35J2MG8DQH", "https://www.tvmaze.com")), a)

    def test_everything_to_press_has_a_name(self):
        for name, words in re.findall(r"<button([^>]*)>(.*?)</button>", Page("index.html").text, re.S):
            self.assertTrue("aria-label=" in name or re.sub(r"<[^>]+>", "", words).strip(), name)

    def test_the_facts_for_search_engines(self):
        read = lambda name: {x["@type"]: x for x in json.loads(re.search(r'ld\+json">(.*?)</script>', Page(name).text, re.S)[1])["@graph"]}      # noqa: E731
        d, bare = read("index.html"), lambda t: re.sub(r"\s+", " ", re.sub(r"<[^>]+>", "", t)).strip()                                       # noqa: E731
        self.assertEqual((d["WebSite"]["name"], d["SoftwareApplication"]["name"], d["SoftwareApplication"]["offers"]["price"]), ("Otium", "Otium", "0"))
        shown = [(bare(q), bare(a)) for q, a in re.findall(r"<details><summary>(.*?)</summary>(.*?)</details>", Page("index.html").text, re.S)]
        self.assertEqual([(q["name"], q["acceptedAnswer"]["text"]) for q in d["FAQPage"]["mainEntity"]], shown)                                # the same words as on the page
        for name in self.PAGES[3:]:
            text = Page(name).text
            self.assertEqual(read(name)["TechArticle"]["headline"], bare(re.search(r"<h1>(.*?)</h1>", text)[1]))
        asked = [re.sub(r"https://otium-library\.vercel\.app", "", u) for u in re.findall(r"<loc>(.*?)</loc>", (AT / "sitemap.xml").read_text(encoding="utf-8"))]
        self.assertEqual(len(asked), len(self.PAGES))
        for name in ("index.html", "download.html", *self.PAGES[3:]):
            text = Page(name).text
            self.assertIn(re.search(r'rel="canonical" href="https://otium-library\.vercel\.app([^"]*)"', text)[1], asked)
            self.assertLessEqual(len(re.search(r"<title>(.*?)</title>", text)[1]), 72, name)
            self.assertLessEqual(len(re.search(r'name="description" content="(.*?)"', text)[1]), 165, name)
        rules = json.loads((AT / "vercel.json").read_text(encoding="utf-8"))
        self.assertEqual({h["source"] for h in rules["headers"]}, {"/", "/rules", "/guides/(.*)", "/download", r"/look/(.*)\.(webp|jpg|svg|woff2|ttf)"})


@unittest.skipUnless(shutil.which("node"), "needs Node")
class Newest(unittest.TestCase):
    """/get and /get/beta: the buttons never have to be changed at a release."""

    def ask(self, what, answer):
        code = f"""globalThis.fetch = async (url) => {{ const f = {answer}; return f(String(url)); }};
            const {{ get }} = await import({json.dumps((AT / "get.js").as_uri())});
            const r = await get(new Request("http://x/api/get{what}")); console.log(r.status, r.headers.get("location"), r.headers.get("cache-control"));"""
        r = subprocess.run([shutil.which("node"), "--input-type=module", "-e", code], capture_output=True, text=True, timeout=60)
        self.assertEqual(r.returncode, 0, r.stderr)
        return r.stdout.strip().split(" ", 2)

    FEED = """(url) => { if (!url.endsWith("/releases.atom")) throw 1; return new Response(%s); }"""

    def feed(self, *tags):
        return self.FEED % json.dumps("".join(f'<link href="https://github.com/otium-library/otium/releases/tag/v{t}"/>' for t in tags))

    def test_stable(self):
        s, to, keep = self.ask("", """(url) => { if (!url.endsWith("/releases/latest")) throw 1; return new Response(null, { status: 302, headers: { Location: "https://github.com/otium-library/otium/releases/tag/v3.5.2" } }); }""")
        self.assertEqual((s, to), ("302", "https://github.com/otium-library/otium/releases/download/v3.5.2/Otium-Setup-3.5.2.exe"))
        self.assertIn("s-maxage", keep)

    def test_beta_is_the_highest_not_the_last(self):
        for tags, want in ((("3.5.3", "3.7.0-beta.9", "3.7.0-beta.10", "3.5.2"), "3.7.0-beta.10"), (("3.7.0-beta.3", "3.7.0", "3.6.9"), "3.7.0"), (("3.10.0-beta.1", "3.9.4"), "3.10.0-beta.1")):
            self.assertTrue(self.ask("?what=beta", self.feed(*tags))[1].endswith(f"/v{want}/Otium-Setup-{want}.exe"), want)

    def test_without_github_it_leads_to_the_list(self):
        for what, end in (("", "/releases/latest"), ("?what=beta", "/releases")):
            for answer in ("() => { throw new Error('away'); }", "() => new Response('busy', { status: 429 })"):
                s, to, keep = self.ask(what, answer)
                self.assertEqual((s, to, keep), ("302", "https://github.com/otium-library/otium" + end, "no-store"))


if __name__ == "__main__":
    unittest.main()
