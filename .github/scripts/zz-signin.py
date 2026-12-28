import http.server, json, sys, urllib.parse
class Handler(http.server.BaseHTTPRequestHandler):
    def answer(self, code, kind, text, headers=()):
        data = text.encode()
        self.send_response(code)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(data)))
        for name, value in headers:
            self.send_header(name, value)
        self.end_headers()
        self.wfile.write(data)
    def do_GET(self):
        url = urllib.parse.urlsplit(self.path)
        query = dict(urllib.parse.parse_qsl(url.query))
        print("GET", self.path, "cookie", self.headers.get("Cookie"), "agent", self.headers.get("User-Agent"), flush=True)
        if url.path == "/connect/userinfo":
            return self.answer(200, "application/json", json.dumps({"name": "Alice Probe"}))
        if url.path != "/connect/authorize":
            return self.answer(404, "text/plain", "none")
        back = query["redirect_uri"] + "?" + urllib.parse.urlencode({"code": "c-1", "state": query.get("state", "")})
        if "now" in query:
            return self.answer(302, "text/plain", "", [("Location", back), ("Set-Cookie", "seen=1; Max-Age=3600")])
        self.answer(200, "text/html", '<!DOCTYPE html><meta name="viewport" content="width=device-width"><title>Probe</title><h2>Probe server</h2><p><a style="font-size:24px" href="' + back.replace("&", "&amp;") + '">Sign in here</a></p>', [("Set-Cookie", "seen=1; Max-Age=3600")])
    def do_POST(self):
        body = self.rfile.read(int(self.headers["Content-Length"])).decode()
        print("POST", self.path, body, flush=True)
        self.answer(200, "application/json", json.dumps({"access_token": "a-1", "refresh_token": "r-1", "expires_in": 3600}))
    def log_message(self, *args):
        pass
http.server.ThreadingHTTPServer(("localhost", 8099), Handler).serve_forever()
