"""Serves the sound-effect catalogue (D:/Github/Heliopause-Audio) and saves Majeric's picks.

The catalogue page (catalogue/catalogue.html) lets you pick one sound per game role; each pick is POSTed here and
written to catalogue/picks.json, which Claude reads to wire the sounds into the game. A plain file server otherwise.

usage: python tools/audio_catalogue_server.py [port] [root]
"""
import http.server
import json
import os
import sys

PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 8766
ROOT = sys.argv[2] if len(sys.argv) > 2 else "D:/Github/Heliopause-Audio"
PICKS = os.path.join(ROOT, "catalogue", "picks.json")


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=ROOT, **kwargs)

    def do_POST(self):
        if self.path.rstrip("/") != "/picks":
            self.send_error(404)
            return
        length = int(self.headers.get("Content-Length", 0))
        try:
            picks = json.loads(self.rfile.read(length) or b"{}")
        except ValueError:
            self.send_error(400, "not JSON")
            return
        with open(PICKS, "w", encoding="utf-8") as f:
            json.dump(picks, f, indent=2)
        self.send_response(204)
        self.end_headers()

    def end_headers(self):
        # Always fetch the latest picks and page
        self.send_header("Cache-Control", "no-store")
        super().end_headers()


if __name__ == "__main__":
    print(f"Serving {ROOT} on http://localhost:{PORT} (picks saved to {PICKS})")
    http.server.ThreadingHTTPServer(("", PORT), Handler).serve_forever()
