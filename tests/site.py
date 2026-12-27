"""Writes the first state of the working pieces into service/index.html, so that the page is complete before its script runs.
Run it after a change to service/look/play.js or data.js: python tests/site.py   (needs Playwright; everything stays on this PC)"""
import functools
import http.server
import re
import threading
from pathlib import Path

from playwright.sync_api import sync_playwright

AT = Path(__file__).resolve().parent.parent / "service"
PIECE = re.compile(r'(<div class="[^"]*"(?: id="[^"]*")?[^>]* data-play="(\w+)"[^>]*>)(?:<!--in-->.*?<!--out-->)?(</div>)', re.S)


class Quiet(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *a):
        pass


def main():
    page = AT / "index.html"
    text = PIECE.sub(r"\1\3", page.read_text(encoding="utf-8"))
    page.write_text(text, encoding="utf-8", newline="\n")
    Quiet.extensions_map.update({".js": "text/javascript", ".webp": "image/webp"})
    s = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Quiet, directory=str(AT)))
    threading.Thread(target=s.serve_forever, daemon=True).start()
    with sync_playwright() as p:
        b = p.chromium.launch()
        g = b.new_page()
        bad = []
        g.on("pageerror", lambda e: bad.append(str(e)))
        g.goto(f"http://127.0.0.1:{s.server_port}/", wait_until="networkidle")
        drawn = g.evaluate('[...document.querySelectorAll("[data-play]")].map(e => e.innerHTML)')
        b.close()
    s.shutdown()
    assert not bad and all(drawn) and not any(" style=" in d for d in drawn), bad
    page.write_text(PIECE.sub(lambda m: f"{m[1]}<!--in-->{drawn.pop(0)}<!--out-->{m[3]}", text), encoding="utf-8", newline="\n")
    print("done")


if __name__ == "__main__":
    main()
