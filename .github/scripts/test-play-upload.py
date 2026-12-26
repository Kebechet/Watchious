#!/usr/bin/env python3
"""Runs the step "Upload to Google Play" of ship-wear-os.yml against a stand-in for Google's servers on this computer.

    .github/scripts/test-play-upload.py <bundle.aab> <package name>

It checks what the step sends: the service account's sign-in, the whole bundle, the release on the track, and the commit. The step has
to run as it is in the file, with gcloud, jq, curl and dotnet.
"""
import base64
import json
import os
import pathlib
import subprocess
import sys
import tempfile
import threading
import urllib.parse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

REPOSITORY = pathlib.Path(__file__).resolve().parents[2]
WORKFLOW = REPOSITORY / ".github/workflows/ship-wear-os.yml"
ACCOUNT = "release@stand-in.iam.gserviceaccount.com"
SCOPE = "https://www.googleapis.com/auth/androidpublisher"
TOKEN = "stand-in-token"
EDIT = "1234"
VERSION_CODE = 57
DRAFT_APP = "Only releases with status draft may be created on draft app."


def step_script(name):
    """The lines of the step's `run: |`, without their indentation."""
    lines = WORKFLOW.read_text(encoding="utf-8").splitlines()
    start = lines.index("        run: |", lines.index(f"      - name: {name}"))
    script = []
    for line in lines[start + 1:]:
        if line.strip() and not line.startswith(" " * 10):
            break
        script.append(line[10:])
    return "\n".join(script)


class Play(BaseHTTPRequestHandler):
    """Answers as Google's token server and the Google Play Developer API do, and keeps what it got."""

    published = True
    knows_account = True
    requests = []

    def handle_request(self):
        body = self.rfile.read(int(self.headers.get("Content-Length", 0)))
        path = urllib.parse.unquote(self.path)
        if path == "/token":
            assertion = urllib.parse.parse_qs(body.decode())["assertion"][0]
            claims = assertion.split(".")[1]
            claims = json.loads(base64.urlsafe_b64decode(claims + "=" * (-len(claims) % 4)))
            self.requests.append(("sign-in", claims["iss"], claims["scope"].split()))
            if not self.knows_account:
                return self.answer(400, {"error": "invalid_grant", "error_description": "Invalid JWT Signature."})
            return self.answer(200, {"access_token": TOKEN, "expires_in": 3600, "token_type": "Bearer"})
        if self.headers.get("Authorization") != f"Bearer {TOKEN}":
            return self.answer(401, {"error": {"code": 401, "message": "The request has no valid token."}})
        self.requests.append((self.command, path, body))
        if path.endswith("/edits") or path.endswith(":commit"):
            return self.answer(200, {"id": EDIT})
        if "/bundles?" in path:
            return self.answer(200, {"versionCode": VERSION_CODE})
        if not self.published and json.loads(body)["releases"][0]["status"] != "draft":
            return self.answer(400, {"error": {"code": 400, "message": DRAFT_APP}})
        return self.answer(200, json.loads(body))

    do_POST = do_PUT = handle_request

    def answer(self, status, content):
        content = json.dumps(content).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(content)))
        self.end_headers()
        self.wfile.write(content)

    def log_message(self, *_):
        pass


def upload(server, bundle, status="completed", published=True, knows_account=True, service_account=None):
    Play.published = published
    Play.knows_account = knows_account
    Play.requests = []
    folder = pathlib.Path(tempfile.mkdtemp())
    (folder / "app.aab").write_bytes(bundle)
    if service_account is None:
        key = subprocess.run(["openssl", "genpkey", "-algorithm", "RSA", "-pkeyopt", "rsa_keygen_bits:2048"], capture_output=True, text=True, check=True).stdout
        service_account = json.dumps({
            "type": "service_account", "project_id": "stand-in", "private_key_id": "1", "private_key": key,
            "client_email": ACCOUNT, "client_id": "1", "token_uri": "https://oauth2.googleapis.com/token",
        })
    workflow = {line.split(":")[0].strip(): line.split(":", 1)[1].strip().strip("'")
                for line in WORKFLOW.read_text(encoding="utf-8").splitlines() if line.startswith(("  PROJECT:", "  FRAMEWORK:"))}
    result = subprocess.run(
        ["bash", "--noprofile", "--norc", "-eo", "pipefail", "-c", step_script("Upload to Google Play")], cwd=REPOSITORY, capture_output=True, text=True,
        env=os.environ | workflow | {
            "RUNNER_TEMP": str(folder), "GITHUB_STEP_SUMMARY": str(folder / "summary.md"), "CLOUDSDK_CONFIG": str(folder / "gcloud"),
            "CLOUDSDK_AUTH_TOKEN_HOST": f"{server}/token",
            "SERVICE_ACCOUNT": service_account, "TRACK": "wear:qa", "STATUS": status, "PLAY": server,
        })
    # Not as GitHub's own error messages, which would show up on a run that is fine.
    print(result.stdout.replace("::error::", "error: "), result.stderr, sep="")
    return result, Play.requests


def check(what, expected, actual):
    if expected != actual:
        sys.exit(f"::error::play upload: {what} should be {expected!r}, but is {actual!r}.")


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    bundle = pathlib.Path(sys.argv[1]).read_bytes()
    app = f"/androidpublisher/v3/applications/{sys.argv[2]}/edits"
    server = ThreadingHTTPServer(("127.0.0.1", 0), Play)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    address = f"http://127.0.0.1:{server.server_port}"

    print("== a published app")
    result, requests = upload(address, bundle)
    check("the exit code", 0, result.returncode)
    check("the account that signs in", ("sign-in", ACCOUNT), requests[0][:2])
    check("the access to Google Play", True, SCOPE in requests[0][2])
    check("the requests", [
        ("POST", app),
        ("POST", f"/upload{app}/{EDIT}/bundles?uploadType=media"),
        ("PUT", f"{app}/{EDIT}/tracks/wear:qa"),
        ("POST", f"{app}/{EDIT}:commit"),
    ], [request[:2] for request in requests[1:]])
    check("the size of the uploaded bundle", len(bundle), len(requests[2][2]))
    check("the uploaded bundle's content", True, requests[2][2] == bundle)
    check("the release", {"releases": [{"versionCodes": [str(VERSION_CODE)], "status": "completed"}]}, json.loads(requests[3][2]))

    print("== an app that was never published")
    result, requests = upload(address, bundle, published=False)
    check("the exit code", 1, result.returncode)
    check("the reason in the log", True, f"::error::Google Play refused the upload: {DRAFT_APP}" in result.stdout)
    check("a commit", False, any(":commit" in request[1] for request in requests))
    result, requests = upload(address, bundle, status="draft", published=False)
    check("the exit code as a draft", 0, result.returncode)
    check("the commit of a draft", f"{app}/{EDIT}:commit", requests[-1][1])

    print("== a service account that Google refuses")
    result, requests = upload(address, bundle, knows_account=False)
    check("the exit code", 1, result.returncode)
    check("the reason in the log", True, "::error::Google gave no access to the service account in PLAY_SERVICE_ACCOUNT." in result.stdout)
    check("the requests", {"sign-in"}, {request[0] for request in requests})

    print("== a secret that is missing")
    result, requests = upload(address, bundle, service_account="")
    check("the exit code", 1, result.returncode)
    check("the reason in the log", True, "::error::The secret PLAY_SERVICE_ACCOUNT is missing." in result.stdout)
    check("the requests", [], requests)
    print("== the upload to Google Play works")


if __name__ == "__main__":
    main()
