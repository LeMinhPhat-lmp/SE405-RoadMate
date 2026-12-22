"""Serve the tracking-only Flutter build and its two public GET endpoints."""

import argparse
from datetime import datetime, timezone
import json
import os
import time
import re
from http.client import HTTPException, HTTPSConnection
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

WEB = Path(__file__).resolve().parents[1] / "build" / "web"
TRACK = r"/track/[a-fA-F0-9]{32}"


DEMO_PATH = "/track/" + "0" * 32


def demo_data(seconds, route):
    # Simulated ride through downtown HCMC. Never contact a real API in demo mode.
    step = int(seconds // 5) % 41
    points = [{"lat": 10.773 + i * .00015, "lng": 106.704 - i * .00011}
              for i in range(41)]
    if route:
        return {"points": points[:step + 1]}
    return {
        "title": "Chuyến đi mô phỏng", "ownerName": "RoadMate Demo", "status": "active",
        "destination": {"name": "Trung tâm TP.HCM", **points[-1]},
        "live": {**points[step], "networkOk": True, "battery": 98 - step,
                 "speed": 15, "updatedAt": datetime.now(timezone.utc).isoformat()},
        "openAlerts": [],
    }


class Viewer(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(WEB), **kwargs)

    def log_message(self, *args):
        # A request path can contain a private sharing token.
        pass

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        # Tile requests need the viewer origin, never its private /track/<token>.
        self.send_header("Referrer-Policy", "strict-origin")
        super().end_headers()

    def do_GET(self):
        if self.headers.get("Host") != f"127.0.0.1:{self.server.server_port}":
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
        if getattr(self.server, "demo", False):
            if path not in ("/api/v1/public" + DEMO_PATH, "/api/v1/public" + DEMO_PATH + "/route"):
                return self.send_error(404)
            payload = demo_data(time.monotonic() - self.server.start, path.endswith("/route"))
            data = json.dumps(payload).encode()
            return self.send_json(200, data)
        connection = HTTPSConnection(self.server.api_host, timeout=9)
        try:
            connection.request("GET", path, headers={"Accept": "application/json"})
            response = connection.getresponse()
            data = response.read()
        except (OSError, HTTPException):
            return self.send_error(502)
        finally:
            connection.close()
        self.send_json(response.status, data)

    def send_json(self, status, data):
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8080, help="Loopback port (default 8080)")
    parser.add_argument("--demo", action="store_true", help="Use simulated locations only")
    args = parser.parse_args()
    api = urlsplit(os.environ.get("ROAD_MATE_API_URL", ""))
    if not args.demo and (api.scheme != "https" or not api.hostname or api.username is not None
            or api.path.rstrip("/") != "/api/v1" or api.query or api.fragment):
        raise SystemExit("Set ROAD_MATE_API_URL to https://<API_HOST>/api/v1")
    if not (WEB / "main.dart.js").is_file():
        raise SystemExit("Build the tracking viewer first. See README.md.")
    with ThreadingHTTPServer(("127.0.0.1", args.port), Viewer) as server:
        server.api_host = api.netloc
        server.demo = args.demo
        server.start = time.monotonic()
        target = DEMO_PATH if args.demo else "/ and paste a test link"
        print(f"Open http://127.0.0.1:{server.server_port}{target}. Ctrl+C stops the viewer.", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
