from __future__ import annotations

import argparse
import gzip
import os
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from mimetypes import guess_type
from pathlib import Path


PROJECT = Path(__file__).resolve().parents[1]
DEFAULT_ROOT = PROJECT / "Build" / "WebGL"


class MobileTestHandler(SimpleHTTPRequestHandler):
    gzip_cache: dict[tuple[str, int, int], bytes] = {}
    gzip_extensions = {".data", ".js", ".json", ".html", ".wasm"}

    extensions_map = {
        **SimpleHTTPRequestHandler.extensions_map,
        ".wasm": "application/wasm",
        ".js": "application/javascript; charset=utf-8",
        ".json": "application/json; charset=utf-8",
        ".data": "application/octet-stream",
    }

    def do_GET(self) -> None:
        if not self.serve_gzip_if_supported(send_body=True):
            super().do_GET()

    def do_HEAD(self) -> None:
        if not self.serve_gzip_if_supported(send_body=False):
            super().do_HEAD()

    def serve_gzip_if_supported(self, send_body: bool) -> bool:
        if "gzip" not in self.headers.get("Accept-Encoding", "").lower():
            return False
        path = Path(self.translate_path(self.path))
        if not path.is_file() or path.suffix.lower() not in self.gzip_extensions:
            return False

        stat = path.stat()
        cache_key = (os.fspath(path), stat.st_size, stat.st_mtime_ns)
        payload = self.gzip_cache.get(cache_key)
        if payload is None:
            with path.open("rb") as source:
                payload = gzip.compress(source.read(), compresslevel=6, mtime=0)
            self.gzip_cache = {cache_key: payload}

        content_type = guess_type(os.fspath(path))[0] or "application/octet-stream"
        self.send_response(200)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(payload)))
        self.send_header("Content-Encoding", "gzip")
        self.send_header("Vary", "Accept-Encoding")
        self.end_headers()
        if send_body:
            self.wfile.write(payload)
        return True

    def end_headers(self) -> None:
        self.send_header("Cache-Control", "no-store, no-cache, must-revalidate")
        self.send_header("Pragma", "no-cache")
        self.send_header("X-Content-Type-Options", "nosniff")
        super().end_headers()

    def log_message(self, format: str, *args: object) -> None:
        print(f"[webgl] {self.address_string()} - {format % args}", flush=True)


def main() -> None:
    parser = argparse.ArgumentParser(description="Serve the StarCoreCannon mobile WebGL test build.")
    parser.add_argument("--root", type=Path, default=DEFAULT_ROOT)
    parser.add_argument("--host", default="0.0.0.0")
    parser.add_argument("--port", type=int, default=8080)
    args = parser.parse_args()

    root = args.root.resolve()
    if not (root / "index.html").is_file():
        raise SystemExit(f"WebGL build not found: {root / 'index.html'}")

    handler = partial(MobileTestHandler, directory=os.fspath(root))
    server = ThreadingHTTPServer((args.host, args.port), handler)
    print(f"Serving {root} on http://{args.host}:{args.port}/", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()


if __name__ == "__main__":
    main()
