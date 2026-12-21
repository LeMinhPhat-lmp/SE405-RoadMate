"""Serve the tracking-only Flutter build and its two public GET endpoints."""

import os
import re
from http.client import HTTPException, HTTPSConnection
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

WEB = Path(__file__).resolve().parents[1] / "build" / "web"
TRACK = r"/track/[a-fA-F0-9]{32}"


class Viewer(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(WEB), **kwargs)

    def log_message(self, *args):
        # A request path can contain a private sharing token.
        pass

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        self.send_header("Referrer-Policy", "no-referrer")
        super().end_headers()

    def do_GET(self):
        if self.headers.get("Host") != "127.0.0.1:8080":
            return self.send_error(400)
        path = urlsplit(self.path).path
        if re.fullmatch("/api/v1/public" + TRACK + "(/route)?", path):
            return self.tracking_data(path)
        if path.startswith("/api/"):
            return self.send_error(404)
        if re.fullmatch(TRACK + "/?", path):
            self.path = "/index.html"
        super().do_GET()

    def tracking_data(self, path):
        # No forwarded cookies, credentials, redirects or user-supplied hosts.
        connection = HTTPSConnection(self.server.api_host, timeout=9)
        try:
            connection.request("GET", path, headers={"Accept": "application/json"})
            response = connection.getresponse()
            data = response.read()
        except (OSError, HTTPException):
            return self.send_error(502)
        finally:
            connection.close()
        self.send_response(response.status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)


if __name__ == "__main__":
    api = urlsplit(os.environ.get("ROAD_MATE_API_URL", ""))
    if (api.scheme != "https" or not api.hostname or api.username is not None
            or api.path.rstrip("/") != "/api/v1" or api.query or api.fragment):
        raise SystemExit("Set ROAD_MATE_API_URL to https://<API_HOST>/api/v1")
    if not (WEB / "main.dart.js").is_file():
        raise SystemExit("Build the tracking viewer first. See README.md.")
    with ThreadingHTTPServer(("127.0.0.1", 8080), Viewer) as server:
        server.api_host = api.netloc
        print("Open http://127.0.0.1:8080/ and paste a test link. Ctrl+C stops the viewer.", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
